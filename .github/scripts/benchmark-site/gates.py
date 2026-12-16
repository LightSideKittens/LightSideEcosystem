"""Gates a number passes before the page may show it. A failing gate never drops a number silently: a phone that fails a
device gate stays in its row with the reason it was excluded, a row that fails a row gate keeps its phones and loses
its summary, and a run without the control arms the gates need publishes nothing.

- Controls are judged on the 95 % interval every comparison gets (`stats.phone_interval`) over the rounds from 1 on of
  every timing launch of the case on the phone. A control fails where its interval lies wholly outside its band: the
  instrument measured a difference it must not show. An interval that reaches into its band passes; its width is the
  precision the case's own comparison intervals carry. A phone without an interval fails with the reason.
- CPU, per phone and case (WP1 v1.8, v1.10): the A/A ratio (net CPU of frames, operation CPU of one-shots) against
  0.97-1.03, and the recovery of the busy loop added to the control's base arm, (control - base) / its own time in the
  slot, against 0.90-1.10. The recovery certifies the instrument only where added main-thread work adds to the
  main thread's time: in one-shot cases, in frame cases without a clock fill, and in frame cases whose base arm the
  fill paced (the fill stayed above its 1 ms floor and the main thread did not wait for present). In unpaced frames
  the main thread's time depends on how its work meets the render thread and job workers on the cores they share, so
  there the recovery is reported and gates nothing. An arm a launch's clock guard counted too few slots for gives that
  launch no rounds (`compare.clock_problem`); a certifying control left without rounds fails the case with those
  launches' clock problems as the reason. A case whose own control certifies nothing (no control, or unpaced frames)
  passes on a phone when every certifying case of its metric passes there in the same run. A failed phone shows no
  CPU comparison of that case and enters no summary of it.
- CPU over all threads (`processCpuMs`, WP1 v1.9), per phone and case: the CPU gate passes, the busy loop's recovery in
  the process total passes against 0.90-1.10 where the control certifies, and every launch ran under the hint
  session, which keeps every thread at one clock; a case whose control certifies nothing follows the phone's
  certifying cases of its metric.
- GPU, per phone and case, on the phone's GPU metric (`gpu`, FrameTimingManager's GPU time, where the phone reports
  it; else `gpuCycles`, Mali's active GPU cycles per frame): the A/A ratio against 0.97-1.03, and on that phone a styled
  arm costs measurably more than the same arm with the default material (the counter sees the effects).
- Each control's launch spread (the A/A's log ratios, the busy loop's recoveries) sets the interval of a phone with
  fewer than three launches; the A/A's also sets it for every comparison of its metric.
- Physical: per engine, styled is never measurably cheaper than plain, and the largest load of a ladder never measurably
  cheaper than the smallest, on every metric but `sync`: that times the synchronous call alone, which every engine
  finishes before the work it defers to the frames, so it need not grow with the load.
- Look: every engine of a styled comparison passed the look calibration (residuals within their tolerances).
- Phones: a row needs intervals from as many phones that passed as the run requires (`build_site_data.py --phones`,
  three for a park run; one when the run is one phone's and every number is that phone's)."""
import math
import statistics

import compare
import stats

MIN_PHONES = 3
AA_RANGE = (0.97, 1.03)
RECOVERY_RANGE = (0.90, 1.10)
PACED_FILL_MS = 1.5
PRESENT_WAIT_MS = 1.0
CERTIFIERS = {'cpu': 'frame case whose positive control certifies main-thread CPU',
              'committed': 'one-shot case with a positive control'}
CPU_METRICS = ('cpu', 'render', 'sync', 'committed')
GATED = {'processCpu': 'process', 'gpu': 'gpu', 'gpuCycles': 'gpu'}
CONTROL_KINDS = ('aa', 'positive', 'gpuBaseline')
PHYSICAL_KINDS = ('effects', 'growth')


def band(group):
    return stats.BANDS[group]


def launch_spread(rows):
    """Per (device, metric, scale): the pooled launch-to-launch spread of a control's launch values, the A/A's log ratios
    (`ratio`) and the busy loop's recoveries (`recovery`); absent where no case had two launches on the phone."""
    spread = {}
    for row in rows:
        if row['comparison'] not in ('aa', 'positive'):
            continue
        for p in row['points']:
            values = p.get('launchValues') or []
            if len(values) > 1:
                mean = statistics.fmean(values)
                acc = spread.setdefault((p['device'], row['metric'], row['scale']), [0.0, 0])
                acc[0] += sum((v - mean) ** 2 for v in values)
                acc[1] += len(values) - 1
    return {key: math.sqrt(total / df) for key, (total, df) in spread.items() if df}


def clock_text(modes):
    def fill(f):
        return f', fill {f["loadMs"]:g} ms per frame' if 'loadMs' in f else f', no fill ({f["reason"]})'
    return '; '.join(m['mode'] + (f' ({m["reason"]})' if m.get('reason') else '') + fill(m['fill']) for m in modes)


def control_verdict(point, accepted, scale, what):
    """A control's estimate and 95 % interval on its own scale (the A/A's ratios, the busy loop's recoveries) and the
    reason it fails: no interval, or one lying wholly outside `accepted`."""
    if not point or not point['launches']:
        return None, f'no {what} rounds'
    if point['lo'] is None:
        return None, f'no {what} interval: {point["method"]}'
    to = math.exp if scale == 'ratio' else float
    value = {k: to(point[k]) for k in ('center', 'lo', 'hi')}
    if accepted[0] <= value['hi'] and value['lo'] <= accepted[1]:
        return value, None
    return value, (f'{what} {value["center"]:.3f}, its 95 % interval {value["lo"]:.3f}-{value["hi"]:.3f} wholly outside '
                   f'{accepted[0]:.2f}-{accepted[1]:.2f}')


def pacing(e):
    """The control's base arm's median fill and present wait in a frame case with a clock fill, and whether its control
    certifies the instrument: always outside such frames, and inside them where the fill paced the base arm."""
    if not e['control'] or not e['frames'] or not e['filled'] or not e['baseFill']:
        return None, bool(e['control'])
    fill = statistics.median(e['baseFill'])
    wait = statistics.median(e['baseWait']) if e['baseWait'] else None
    return ({'fillMs': fill, 'presentWaitMs': wait},
            fill >= PACED_FILL_MS and (wait is None or wait < PRESENT_WAIT_MS))


def case_gates(timing, rows, gpu_results):
    """Per (device, case): the `cpu`, `process` (CPU over all threads, `processCpuMs`) and `gpu` verdicts with the
    control intervals they rest on, whether the case's control certifies the instrument and the base arm's pacing it
    rests on, the clock modes, the clock scale (median `controlBusyMs / controlMsAtCalibration`), the threads the clock
    session covered and why launches that gave no rounds did not hold one main-thread speed."""
    controls = {(r['comparison'], r['case'], r['metric'], p['device']): p
                for r in rows if r['comparison'] in ('aa', 'positive') for p in r['points']}
    pooled = {}
    for case, launches in compare.by_case(timing).items():
        control, base = next(((a, b) for kind, a, b, _, _ in compare.pairs(launches[0].arms) if kind == 'positive'),
                             (None, None))
        for launch in launches:
            entry = pooled.setdefault((launch.device, case), {
                'scale': [], 'runs': set(), 'modes': [], 'threads': set(), 'unavailable': set(), 'control': control,
                'cpu': 'committed' if launch.kind == 'oneShot' else 'cpu', 'frames': launch.kind == 'frames',
                'clockProblems': [], 'launches': 0, 'filled': True, 'baseFill': [], 'baseWait': []})
            entry['filled'] = entry['filled'] and 'loadMs' in (launch.clock.get('fill') or {})
            entry['runs'].add(launch.run)
            entry['launches'] += 1
            problem = compare.clock_problem(launch)
            if problem:
                entry['clockProblems'].append(problem)
            entry['threads'].add(launch.clock_threads)
            mode = {k: launch.clock[k] for k in ('mode', 'reason', 'fill') if launch.clock.get(k)}
            if mode not in entry['modes']:
                entry['modes'].append(mode)
            if launch.process_cpu['status'] != 'measured':
                entry['unavailable'].add(launch.process_cpu['reason'])
            if control:
                gated = compare.measured(launch, True)
                entry['scale'] += [r.slots[control]['controlBusy'] / r.slots[control]['controlAt']
                                   for r in gated if control in r.slots and r.slots[control]['controlAt']]
                for key, field in (('baseFill', 'fill'), ('baseWait', 'presentWait')):
                    entry[key] += [r.slots[base][field] for r in gated
                                   if base in r.slots and r.slots[base][field] is not None]

    out = {}
    for (device, case), e in pooled.items():
        paced, certifying = pacing(e)
        aa_cpu, cpu_reason = control_verdict(controls.get(('aa', case, e['cpu'], device)), AA_RANGE, 'ratio', 'A/A')
        recovery = process_recovery = process_reason = None
        if e['control']:
            recovery, reason = control_verdict(controls.get(('positive', case, e['cpu'], device)), RECOVERY_RANGE,
                                               'recovery', 'busy-loop recovery in main-thread CPU')
            process_recovery, process_failure = control_verdict(
                controls.get(('positive', case, 'processCpu', device)), RECOVERY_RANGE, 'recovery',
                'busy-loop recovery in CPU over all threads')
            if certifying:
                cpu_reason = cpu_reason or reason
                process_reason = process_failure
        if e['clockProblems'] and (aa_cpu is None or certifying and recovery is None):
            cpu_reason = '; '.join(e['clockProblems'])
        if e['unavailable']:
            process_reason = '; '.join(sorted(e['unavailable']))
        elif any(m['mode'] != 'hint' for m in e['modes']):
            process_reason = 'CPU over all threads counts only under the hint session, which covers every thread'
        gpu_metric = next((m for m in compare.GPU_METRICS
                           if (controls.get(('aa', case, m, device)) or {}).get('launches')), None)
        aa_gpu, gpu_reason = (control_verdict(controls.get(('aa', case, gpu_metric, device)), AA_RANGE, 'ratio',
                                              'GPU A/A') if e['frames'] and gpu_metric else (None, None))
        if e['frames'] and gpu_metric is None:
            gpu_reason = 'the phone reported neither GPU time nor GPU cycles'
        counter = gpu_results.get((device, gpu_metric))
        if e['frames'] and not gpu_reason:
            gpu_reason = 'no GPU counter control on this phone' if counter is None else counter['reason']
        out[(device, case)] = {'device': device, 'case': case, 'runs': sorted(e['runs']), 'controlled': bool(e['control']),
                               'certifying': certifying, 'pacing': paced, 'cpuMetric': e['cpu'],
                               'aa': aa_cpu, 'recovery': recovery, 'processRecovery': process_recovery, 'gpuAa': aa_gpu,
                               'gpuMetric': gpu_metric,
                               'clockScale': statistics.median(e['scale']) if e['scale'] else None,
                               'clock': e['modes'], 'clockThreads': sorted(e['threads']),
                               'unsettledLaunches': e['clockProblems'],
                               'cpu': {'pass': cpu_reason is None, 'reason': cpu_reason},
                               'process': {'pass': process_reason is None, 'reason': process_reason},
                               'gpu': {'pass': gpu_reason is None, 'reason': gpu_reason} if e['frames'] else None}
    for (device, case), g in out.items():
        if g['certifying']:
            continue
        mates = [m for m in out.values() if m['device'] == device and m['certifying'] and
                 m['cpuMetric'] == g['cpuMetric'] and set(m['runs']) & set(g['runs'])]
        for kind in ('cpu', 'process'):
            failed = sorted(m['case'] for m in mates if not m[kind]['pass'])
            if not g[kind]['pass']:
                continue
            if not mates:
                g[kind] = {'pass': False, 'reason': f'no {CERTIFIERS[g["cpuMetric"]]} ran on this phone in this run'}
            elif failed:
                g[kind] = {'pass': False, 'reason': f'the cases certifying it on this phone failed: {", ".join(failed)}'}
    for g in out.values():
        if not g['cpu']['pass']:
            g['process'] = {'pass': False, 'reason': g['cpu']['reason']}
        for kind in ('cpu', 'process'):
            if not g[kind]['pass']:
                g[kind]['reason'] += f'; clock {clock_text(g["clock"])}'
    return out


def clocks(gates_by_case):
    """Per device: the clock modes of its launches and the clock scale over every control slot."""
    phones = {}
    for g in gates_by_case.values():
        phone = phones.setdefault(g['device'], {'modes': [], 'scales': []})
        phone['modes'] += [m for m in g['clock'] if m not in phone['modes']]
        if g['clockScale'] is not None:
            phone['scales'].append(g['clockScale'])
    return {d: {'modes': p['modes'], 'scale': statistics.median(p['scales']) if p['scales'] else None}
            for d, p in sorted(phones.items())}


def gpu_counter(rows):
    """Per (device, GPU metric): whether that metric sees the cost of effects over the default material; a phone that
    reported none of it in a control case fails with that reason instead."""
    results = {}
    for row in rows:
        if row['comparison'] != 'gpuBaseline' or row['metric'] not in compare.GPU_METRICS:
            continue
        for p in row['points']:
            key = (p['device'], row['metric'])
            if not results.get(key, (True,))[0]:
                continue
            if p.get('lo') is None:
                results[key] = (False, f'the phone reported no {row["metric"]} in {row["case"]}')
                continue
            ok = p['lo'] > math.log1p(band(p['group']))
            results[key] = (ok, None if ok else f'{row["metric"]} does not see the effects in {row["case"]}')
    return {key: {'pass': ok, 'reason': reason} for key, (ok, reason) in results.items()}


def physical(rows):
    """(case, arm name, threads, metric) keys whose styled arm ran measurably cheaper than plain, or whose largest load ran
    measurably cheaper than the smallest, with the phones that showed it."""
    violations = {}
    for row in rows:
        if row['comparison'] not in PHYSICAL_KINDS or row['metric'] == 'sync':
            continue
        phones = [p['device'] for p in row['points'] if p.get('hi') is not None and p['hi'] < 0]
        if phones:
            arm = row['aArm']
            what = 'styled cheaper than plain' if row['comparison'] == 'effects' else 'larger load cheaper than smaller'
            violations[(row['case'], arm['name'], arm['threads'], row['metric'])] = f'{what} on {", ".join(phones)}'
    return violations


LOOK_ENGINE_ARMS = {'uiToolkit': 'uitk'}


def look(calibration):
    """Per engine, named as arm descriptors name it: whether every reported size on every phone lies within its
    tolerances. `calibration` maps device to the run's `lookCalibration` record: {engines: {engine: {sizes: {size:
    {measure: {residual, tolerance}}}}}}, whose engine ids are the look suite's (`uiToolkit` for the arms' `uitk`)."""
    results = {}
    for device, record in calibration.items():
        for look_engine, entry in (record.get('engines') or {}).items():
            engine = LOOK_ENGINE_ARMS.get(look_engine, look_engine)
            for size, measures in (entry.get('sizes') or {}).items():
                for measure, m in measures.items():
                    if abs(m['residual']) > m['tolerance']:
                        results.setdefault(engine, []).append(
                            f'{measure} at {size} on {device}: {m["residual"]:+.3g} beyond ±{m["tolerance"]:.3g}')
                results.setdefault(engine, [])
    return {engine: {'pass': not failures, 'reason': '; '.join(failures) or None} for engine, failures in results.items()}


def device_gate(point, case, metric, gates_by_case):
    """The reason a phone's point of a case may not enter a summary, or None."""
    kind = 'cpu' if metric in CPU_METRICS else GATED.get(metric)
    if kind is None:
        return None
    verdict = (gates_by_case.get((point['device'], case)) or {}).get(kind)
    if verdict is None:
        return f'no {kind} gate for this case on this phone'
    return None if verdict['pass'] else verdict['reason']


def apply(rows, gates_by_case, physical_violations, look_results, phones_needed):
    """Marks every non-control row: excluded phones with their reason, `blocked` reasons, and the summary across the
    phones that passed (absent when blocked or when fewer than `phones_needed` passed)."""
    for row in rows:
        if row['comparison'] in CONTROL_KINDS:
            continue
        blocked = []
        lower, higher = direction_words(row)
        for p in row['points']:
            p['excluded'] = device_gate(p, row['case'], row['metric'], gates_by_case)
            if not p['excluded'] and p.get('belowReference'):
                p['excluded'] = (f'net work at or below the in-launch reference in {p["belowReference"]} rounds: '
                                 f'the ratio is not defined, see the absolute cost')
            if not p['excluded']:
                p['claim'] = stats.wording(p, band(p['group']), lower, higher)
        for arm in (row['aArm'], row['bArm']):
            violation = physical_violations.get((row['case'], arm['name'], arm['threads'], row['metric']))
            if violation:
                blocked.append(f'physical gate: {violation}')
            if arm.get('style') == 'styled':
                verdict = look_results.get(arm.get('engine'))
                if verdict is None:
                    blocked.append(f'look gate: no calibration for {arm.get("engine")}')
                elif not verdict['pass']:
                    blocked.append(f'look gate: {verdict["reason"]}')
        kept = [p for p in row['points'] if not p['excluded'] and p.get('lo') is not None]
        if len(kept) < phones_needed:
            passed = f'{len(kept)} phone' + ('' if len(kept) == 1 else 's')
            blocked.append(f'{passed} passed the gates, {phones_needed} needed')
        row['blocked'] = sorted(set(blocked))
        row['summary'] = None if row['blocked'] else stats.across_phones(kept, band, lower, higher)
        if row['summary'] is not None and not any(p['tier'] == 'entry' for p in kept):
            row['summary']['noEntryPhone'] = True


def direction_words(row):
    if row['comparison'] == 'effects':
        return 'cheaper with effects', 'dearer with effects'
    if row['comparison'] == 'growth':
        return 'cheaper at the larger load', 'dearer at the larger load'
    return 'faster', 'slower'


def run_level(rows):
    """Reasons the whole run may not publish: control arms missing altogether."""
    reasons = []
    if not any(row['comparison'] == 'aa' for row in rows):
        reasons.append('the run has no A/A arms')
    if not any(row['comparison'] == 'positive' for row in rows):
        reasons.append('the run has no positive control arm')
    return reasons
