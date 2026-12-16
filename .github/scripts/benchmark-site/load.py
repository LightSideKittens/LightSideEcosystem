"""Reads the launches of a full check: every per-device result file of the extracted `BenchmarkJson-*` folders, one
launch each. A timing launch holds one case record with all its arms measured in rounds; a memory launch holds one
arm's record in a process of its own, naming its timing case (`memoryCase`) and describing itself (`armInfo`); the
memory launches of `reference` hold the empty scene, the floor of what a scene adds. The only module that knows the result schema (wp/WP1-contract.md v1.7, Benchmarks/SPEC.md)."""
import glob
import json
import os
from dataclasses import dataclass, field, replace

import devices

MIB = 1024.0 * 1024.0
HOT = {'severe', 'critical', 'emergency', 'shutdown', 'serious'}
SKIP = ('meta', 'systemInfo', 'config', 'phaseNotes', 'errors')
REFERENCE = 'reference'
SPECIAL = ('cycles', 'hidden')


@dataclass(frozen=True)
class Arm:
    id: str
    engine: str
    threads: str
    style: str
    load: float
    control: str
    variant: str = ''
    comparable: bool = True


@dataclass
class Round:
    index: int
    warmup: bool
    order: list
    hot: bool
    slots: dict
    steady: bool


@dataclass
class Timing:
    platform: str
    device: str
    run: str
    case: str
    repeat: int
    seed: int
    clock: dict
    clock_threads: int
    process_cpu: dict
    settings: dict
    cold: bool
    arms: dict
    rounds: list
    clock_guard: dict
    short: list
    workload: dict = field(default_factory=dict)
    font: dict = field(default_factory=dict)
    suite: str = ''
    kind: str = 'frames'


@dataclass
class Memory:
    platform: str
    device: str
    run: str
    suite: str
    arm: str
    repeat: int
    steady: float
    peak: float
    start: float
    footprint: float
    gpu: float
    case: str
    info: Arm

    @property
    def dirty(self):
        return self.steady - self.gpu if self.gpu is not None else None


@dataclass
class Check:
    timing: list
    memory: list
    provenance: set
    dates: set
    look: dict
    phones: dict
    unmeasured: list
    special: list = field(default_factory=list)


def documents(roots):
    """(run dir, platform, device token, document) of every per-device result file of phones."""
    for root in roots:
        for folder in sorted(glob.glob(os.path.join(root, 'BenchmarkJson-*'))):
            platform = os.path.basename(folder).split('-')[-1]
            if platform not in devices.PHONE_PLATFORMS:
                continue
            for path in sorted(glob.glob(os.path.join(folder, 'benchmarkResults_*.json'))):
                yield root, platform, devices.device_token(os.path.basename(path)), json.load(open(path, encoding='utf-8-sig'))


def record_of(document, key):
    """(section name, record) of the suite record named `key` in whichever suite section of the document carries it."""
    for name, section in document.items():
        if name in SKIP or not isinstance(section, dict):
            continue
        record = section.get(key)
        if isinstance(record, dict):
            return name, record
    raise SystemExit(f'no suite section of the launch holds {key!r}')


def median(summary):
    v = summary.get('median') if isinstance(summary, dict) else summary
    return float(v) if isinstance(v, (int, float)) else None


def slot_values(slot, calibration):
    """The values a reducer reads from one slot of a frame or one-shot case. A control slot carries its busy loop's
    time in the slot (`controlBusy`) and the loop's price at the calibrated clock (`controlAt`: the slot's own in a
    one-shot case, the record's `calibration` in a frame case). A frame slot carries the clock fill's time per frame
    (`fill`) and the main thread's wait for present (`presentWait`)."""
    metrics = slot.get('metrics') or {}
    render = metrics.get('render') or {}
    cycles = median((metrics.get('gpuCounters') or {}).get('activeCycles'))
    return {'cpu': median(slot.get('cpuMs')), 'processCpu': median(slot.get('processCpuMs')),
            'render': median((slot.get('threadCpuMs') or {}).get('render')),
            'gpu': median(metrics.get('gpuMs')), 'gpuCycles': cycles / 1e6 if cycles is not None else None,
            'canvas': median(metrics.get('canvasMs')),
            'objects': median(metrics.get('allocatedObjects')), 'sync': median(slot.get('syncMs')),
            'committed': median(slot.get('workMs')), 'frames': median(slot.get('frames')),
            'triangles': median(render.get('triangles')), 'draws': median(render.get('drawCalls')),
            'fill': median(metrics.get('fillMs')), 'presentWait': median(metrics.get('cpuPresentWaitMs')),
            'controlBusy': median(slot.get('controlBusyMs')),
            'controlAt': median(slot.get('controlMsAtCalibration', calibration)) if 'controlBusyMs' in slot else None}


def describe(arm_id, d):
    """One arm from its descriptor; a case arm drawn with the default material is the GPU counter's `gpuBaseline`."""
    control = d.get('control') or ''
    if control == 'reference':
        return Arm(arm_id, 'reference', '', '', 0.0, '')
    if not control and d.get('baseline'):
        control = 'gpuBaseline'
    return Arm(arm_id, d['engine'], d.get('threads') or '', d['style'], float(d.get('load') or 0), control,
               d.get('variant') or '', d.get('comparable', True) is not False)


def check_control(record, arms):
    """A positive control rides the arm `controlBase` names: a case arm not on parallel threads, described as the
    control is."""
    controls = [a for a in arms.values() if a.control == 'positive']
    if not controls:
        return
    base = arms.get(record.get('controlBase'))
    described = lambda a: (a.engine, a.variant, a.threads, a.style, a.load)
    if len(controls) != 1 or base is None or base.control or base.threads == 'parallel' or \
            described(base) != described(controls[0]):
        raise SystemExit(f'positive control {[c.id for c in controls]} does not ride a non-parallel case arm described '
                         f'alike and named by controlBase {record.get("controlBase")!r}')


def arms_of(record):
    """Arm descriptors of a case record from `armInfo`: the reference arm, the gate arms (`aa`, `positive`) and the case
    arms."""
    info = record['armInfo']
    missing = [a for a in record['arms'] if a not in info]
    if missing:
        raise SystemExit(f'arms {missing} have no armInfo entry')
    arms = {arm_id: describe(arm_id, info[arm_id]) for arm_id in record['arms']}
    check_control(record, arms)
    return arms


def thermal_status(reading):
    return str((reading or {}).get('status', (reading or {}).get('state', ''))).lower()


CLOCK_MODES = ('hint', 'none')


def clock_of(config, record, where):
    """The launch's clock (`config.clock`: `hint` with its target, or `none` with the reason; the frame fill's load per
    frame, or `none` with the reason) and the threads its session covered (`clockThreads`, 0 for a free clock)."""
    clock = config.get('clock') or {}
    fill = clock.get('fill') or {}
    mode_ok = clock.get('mode') in CLOCK_MODES and (clock['mode'] != 'none' or clock.get('reason'))
    fill_ok = {'frameIntervalMs', 'loadMs'} <= fill.keys() or (fill.get('status') == 'none' and fill.get('reason'))
    if not mode_ok or not fill_ok or not isinstance(record.get('clockThreads'), int):
        raise SystemExit(f'{where}: config.clock {clock} or clockThreads {record.get("clockThreads")!r} is not the v1.11 '
                         f'shape (mode hint, or none with a reason; fill with its load, or none with a reason; an '
                         f'integer clockThreads)')
    return clock, record['clockThreads']


def process_cpu_of(record, where):
    """Whether the launch read the process's CPU time over all threads (`processCpu`: measured with its source, or
    unavailable with the reason)."""
    process = record.get('processCpu') or {}
    if process.get('status') not in ('measured', 'unavailable') or \
            (process['status'] == 'unavailable' and not process.get('reason')):
        raise SystemExit(f'{where}: processCpu {process} is not the v1.9 shape (measured, or unavailable with a reason)')
    return process


SLOT_STATUSES = ('counted', 'rejected', 'superseded', 'unmonitored')
COUNTED = ('counted', 'unmonitored')


def clock_guard_of(record, where):
    """The launch's clock guard (`clockGuard`: monitored or unmonitored, the state's speed, slots needed per arm, the
    fewest counted, rounds judged, and whether every arm had enough), round 0's `clock.steady` (whether its slots ran
    at one speed) and, from round 1 on, each slot's `clock` status, which says whether the slot ran at the counted
    state's level."""
    guard = record.get('clockGuard') or {}
    rounds_ok = all(isinstance((r.get('clock') or {}).get('steady'), bool) for r in record['rounds'] if r['round'] == 0)
    slots_ok = all((s.get('clock') or {}).get('status') in SLOT_STATUSES
                   for r in record['rounds'] if r['round'] >= 1 for s in r['slots'].values())
    shape_ok = isinstance(guard.get('complete'), bool) and isinstance(guard.get('levelTolerance'), float)
    if guard.get('status') not in ('monitored', 'unmonitored') or not shape_ok or not rounds_ok or not slots_ok:
        raise SystemExit(f"{where}: clockGuard {guard} or a round's clock is not the v1.15 shape (a guard monitored or "
                         f"unmonitored with complete and levelTolerance, round 0's clock steady, and from round 1 on every slot's clock "
                         f"status one of {', '.join(SLOT_STATUSES)})")
    return guard


def short_arms(record, guard):
    """Arms the clock guard counted fewer than its needed slots for from round 1 on: none where it completed."""
    if guard['complete']:
        return []
    counts = {}
    for raw in record['rounds']:
        if raw['round'] >= 1:
            for arm, slot in raw['slots'].items():
                counts[arm] = counts.get(arm, 0) + (slot['clock']['status'] in COUNTED)
    return sorted(arm for arm, n in counts.items() if n < guard['needed'])


def counted(raw, short):
    """A round's slots the comparisons read: every slot of round 0, which the clock guard does not judge, and from round
    1 on the slots it counted of the arms it counted enough slots for."""
    return {arm: slot for arm, slot in raw['slots'].items()
            if raw['round'] == 0 or slot['clock']['status'] in COUNTED and arm not in short}


def timing(root, platform, device, record, meta, config):
    where = f'{device} {meta["participant"]}'
    guard = clock_guard_of(record, where)
    short = short_arms(record, guard)
    thermal = record.get('thermal') or []
    rounds = []
    for raw in record['rounds']:
        k = raw['round']
        before = thermal_status(thermal[k]) if k < len(thermal) else ''
        after = thermal_status(thermal[k + 1]) if k + 1 < len(thermal) else ''
        warmup = bool(raw.get('warmup')) or record.get('kind') == 'oneShot' and k == 0
        rounds.append(Round(k, warmup, list(raw['order']), before != after or before in HOT or after in HOT,
                            {arm: slot_values(slot, record.get('controlMsAtCalibration'))
                             for arm, slot in counted(raw, short).items()},
                            raw['clock'].get('steady')))
    return Timing(platform, device, root, meta['participant'], int(meta['repeat']), int(record['seed']),
                  *clock_of(config, record, where), process_cpu_of(record, where), record.get('settings') or {},
                  bool(record.get('coldResult')), arms_of(record), rounds, guard, short,
                  record.get('workload') or {}, record.get('font') or {})


def memory(root, platform, device, section, record, meta):
    metrics = record['metrics']
    setup = record['setupPeak']['footprint']
    frames = metrics['processPeak']['footprint']
    system = metrics['systemFootprint']
    unseen = system['dirty'] - frames['end']
    graphics = system.get('graphics')
    top = max(setup['peak'], frames['peak'])
    participant = meta['participant']
    if participant != REFERENCE and ('memoryCase' not in record or 'armInfo' not in record):
        raise SystemExit(f'memory launch {participant} names no memoryCase or armInfo')
    return Memory(platform, device, root, section, participant, int(meta['repeat']), (frames['mean'] + unseen) / MIB,
                  (top + unseen) / MIB, setup['start'] / MIB, frames['mean'] / MIB,
                  graphics / MIB if graphics is not None else None, record.get('memoryCase', ''),
                  describe(participant, record.get('armInfo') or {'control': 'reference'}))


def load(roots):
    """Every launch of the full check. Raises when one launch identity appears twice (two runs feeding one number) or a
    memory launch names a case no timing launch measured."""
    check = Check([], [], set(), set(), {}, {}, [])
    seen = set()
    for root, platform, device, document in documents(roots):
        meta = document.get('meta') or {}
        info = document.get('systemInfo') or {}
        devices.phone(device)
        check.phones.setdefault(device, {'platform': platform, 'model': info.get('deviceModel'),
                                         'os': info.get('operatingSystem'), 'gpu': info.get('graphicsDeviceName'),
                                         'driver': info.get('graphicsDeviceVersion'), 'cores': info.get('processorCount'),
                                         'ramMb': info.get('systemMemorySize'), 'refreshHz': info.get('screenRefreshRateHz'),
                                         'pipeline': info.get('renderPipeline'), 'backend': info.get('scriptingBackend'),
                                         'debug': info.get('isDebugBuild')})
        check.dates.add(str(meta.get('utc', ''))[:10])
        check.provenance.add((meta.get('commit'), meta.get('branch'), meta.get('submoduleCommit'), info.get('unityVersion'),
                              tuple(meta.get('launchArguments') or ())))
        if 'lookCalibration' in document:
            check.look[device] = document['lookCalibration']
        participant = meta.get('participant')
        if participant is None:
            continue
        section, record = record_of(document, participant)
        check.phones[device].setdefault('suites', set()).add(section)
        kind = 'time' if record.get('kind') in ('frames', 'oneShot') else 'memory'
        identity = (device, section, participant, kind, meta['repeat'])
        if identity in seen:
            raise SystemExit(f'launch {identity} appears twice in the inputs: one number would come from two runs')
        seen.add(identity)
        for engine, reason in (record.get('unsupported') or {}).items():
            check.unmeasured.append({'device': device, 'participant': participant, 'kind': kind, 'repeat': meta['repeat'],
                                     'status': 'unsupported', 'engine': engine, 'reason': reason})
        if record.get('status') != 'measured':
            check.unmeasured.append({'device': device, 'participant': participant, 'kind': kind, 'repeat': meta['repeat'],
                                     'status': record.get('status'), 'reason': record.get('reason')})
        elif kind == 'time':
            launch = timing(root, platform, device, record, meta, document.get('config') or {})
            launch.suite = section
            launch.kind = record['kind']
            check.timing.append(launch)
        elif (record.get('armInfo') or {}).get('variant') in SPECIAL:
            check.special.append({'device': device, 'case': record['memoryCase'], 'variant': record['armInfo']['variant'],
                                  'repeat': meta['repeat'], 'record': record})
        else:
            check.memory.append(memory(root, platform, device, section, record, meta))
    cases = {launch.case for launch in check.timing}
    for launch in check.memory:
        if launch.arm != REFERENCE and launch.case not in cases:
            raise SystemExit(f'memory launches of {launch.arm} name case {launch.case!r}, which no timing launch measured')
    drop_shared_variants(check)
    return check


def drop_shared_variants(check):
    """Drops the variant words every engine arm of a case carries, in its timing and memory launches alike: such a word
    tells no two arms apart, and kept it would rename the case's rivals."""
    shared = {}
    for launch in check.timing:
        words = [set(a.variant.split('.')) - {''} for a in launch.arms.values() if a.engine != 'reference']
        shared[launch.case] = set.intersection(*words) if words else set()

    def strip(arm, words):
        if arm.engine == 'reference' or not words:
            return arm
        return replace(arm, variant='.'.join(w for w in arm.variant.split('.') if w not in words))

    for launch in check.timing:
        launch.arms = {i: strip(a, shared[launch.case]) for i, a in launch.arms.items()}
    for launch in check.memory:
        launch.info = strip(launch.info, shared.get(launch.case, set()))
