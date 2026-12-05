using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace LightSide.Benchmark
{
    /// <summary>
    /// Judge of the slots of one case that ran in one device state, each at the main-thread speed its slot read: the
    /// fill's speed in frame cases (<see cref="BenchmarkClock.LastFillSpeed"/>), the spin before the operation in one-shot
    /// cases.
    /// </summary>
    /// <remarks>
    /// The device state is the run of judged rounds since its last change. A round's speed is the median of its slots'
    /// speeds; two consecutive rounds whose speeds agree within <see cref="Tolerance"/> and both lie away from the state's
    /// speed (the median of its rounds' speeds) start a new state and supersede the earlier state's slots. A round away
    /// from the state that the next round does not confirm stays in the state. A slot counts when its median absolute
    /// deviation is within <see cref="Tolerance"/> of its median and its median lies at its arm's speed in the state. In
    /// frame cases arms differ from each other at one clock (their threads share the cores with the fill), so an arm's
    /// speed is its own median over the state, within <see cref="Tolerance"/>. A spin reads the clock alone, so in
    /// one-shot cases every arm's speed is the state's level, the slot speed with the most slots of the state within
    /// <see cref="LevelTolerance"/>, within that tolerance: a device that steps between clocks within a round would
    /// otherwise count one arm at one clock and another arm at the other. Slot statuses are final only after
    /// <see cref="Finish"/>. A state gets twice the needed slots plus two judged rounds to count them, and a case at most
    /// twice that many in all. Each judged round carries <c>clock.speed</c>, and each of its slots carries
    /// <c>clock</c>: <c>status</c> (<c>counted</c>, <c>rejected</c>, <c>superseded</c> or <c>unmonitored</c>) and
    /// <c>reason</c> where rejected or superseded. Where the player paces no frames no fill runs, so every slot of a round
    /// with no speed read counts as <c>unmonitored</c>. Every judged round carries the same arms.
    /// </remarks>
    internal sealed class BenchmarkClockGuard
    {
        /// <summary>
        /// Largest relative difference between two rounds' speeds, between a slot's speed and its arm's speed in the state,
        /// and between a slot's frames and their median.
        /// </summary>
        internal const double Tolerance = 0.15;

        /// <summary>
        /// Largest relative difference between a one-shot slot's speed and the state's level, and the window that picks
        /// the level.
        /// </summary>
        internal const double LevelTolerance = 0.05;

        readonly int needed;
        readonly int limit;
        readonly bool oneLevel;
        readonly List<Judged> state = new();
        Judged pending;
        int judged;
        int stateStart;
        int superseded;

        /// <summary>Counts toward <paramref name="needed"/> slots per arm, every arm at the state's level where <paramref name="oneLevel"/>.</summary>
        internal BenchmarkClockGuard(int needed, bool oneLevel)
        {
            this.needed = needed;
            this.oneLevel = oneLevel;
            limit = 2 * needed + 2;
        }

        /// <summary>Whether every arm has enough counted slots or the judging limit is spent.</summary>
        internal bool Done => judged - stateStart >= limit || judged >= 2 * limit || state.Count > 0 && Mark(false) >= needed;

        /// <summary>
        /// Writes an unjudged round's <c>clock</c>: <c>speed</c>, the median of its slots' <paramref name="speed"/>
        /// summaries, and <c>steady</c>, whether every slot read a speed within <see cref="Tolerance"/> of its median and
        /// the slots lie at one speed: the slowest within <see cref="Tolerance"/> of the fastest in frame cases, every slot
        /// within <see cref="LevelTolerance"/> of the round's level in one-shot cases.
        /// </summary>
        internal void Note(JObject round, Func<JToken, JToken> speed)
        {
            var noted = Read(round, speed);
            var steady = noted.Speed != null;
            var speeds = new List<double>(noted.Slots.Count);
            foreach (var slot in noted.Slots.Values)
            {
                steady &= slot.Read && slot.Deviation / slot.Median <= Tolerance;
                if (slot.Read) speeds.Add(slot.Median);
            }
            if (steady)
            {
                speeds.Sort();
                if (!oneLevel) steady = Agrees(speeds[0], speeds[speeds.Count - 1]);
                else
                {
                    var level = Level(speeds);
                    foreach (var value in speeds) steady &= Agrees(value, level, LevelTolerance);
                }
            }
            round["clock"]["steady"] = steady;
        }

        /// <summary>Judges a finished round from each slot's <paramref name="speed"/> summary and writes its <c>clock.speed</c>.</summary>
        internal void Judge(JObject round, Func<JToken, JToken> speed)
        {
            judged++;
            var current = Read(round, speed);
            if (current.Speed is not { } value || StateSpeed() is not { } reference)
            {
                state.Add(current);
                return;
            }
            if (pending != null)
            {
                if (Agrees(value, pending.Speed.Value) && !Agrees(value, reference))
                {
                    foreach (var old in state)
                    foreach (var slot in old.Slots.Values)
                        Write(slot.Record, "superseded", "the clock moved to other speeds and held");
                    superseded += state.Count;
                    state.Clear();
                    state.Add(pending);
                    state.Add(current);
                    stateStart = judged - 2;
                    pending = null;
                    return;
                }
                state.Add(pending);
                pending = null;
            }
            if (Agrees(value, reference)) state.Add(current);
            else pending = current;
        }

        /// <summary>
        /// Settles every slot's status and describes the outcome: tolerance, the state's speed, in one-shot cases
        /// <c>level</c> and <c>levelTolerance</c>, slots needed per arm, the fewest counted for any arm, rounds judged and
        /// superseded, and <c>complete</c>, false when the limit ran out before every arm had enough.
        /// </summary>
        internal JObject Finish()
        {
            if (pending != null) state.Add(pending);
            pending = null;
            var counted = Mark(true);
            var speed = StateSpeed();
            var outcome = new JObject
            {
                ["status"] = speed == null ? "unmonitored" : "monitored",
                ["tolerance"] = Tolerance,
                ["speed"] = speed is { } value ? Math.Round(value, 4) : JValue.CreateNull()
            };
            if (oneLevel)
            {
                outcome["level"] = speed == null ? JValue.CreateNull() : Math.Round(Level(SlotSpeeds()), 4);
                outcome["levelTolerance"] = LevelTolerance;
            }
            outcome["needed"] = needed;
            outcome["counted"] = counted;
            outcome["judged"] = judged;
            outcome["superseded"] = superseded;
            outcome["complete"] = counted >= needed;
            return outcome;
        }

        Dictionary<string, List<double>> SlotSpeeds()
        {
            var speeds = new Dictionary<string, List<double>>();
            foreach (var round in state)
            foreach (var slot in round.Slots)
                if (slot.Value.Read)
                {
                    if (!speeds.TryGetValue(slot.Key, out var list)) speeds[slot.Key] = list = new List<double>();
                    list.Add(slot.Value.Median);
                }
            return speeds;
        }

        int Mark(bool write)
        {
            var speeds = SlotSpeeds();
            var level = oneLevel ? Level(speeds) : 0d;
            var armSpeeds = new Dictionary<string, double>(speeds.Count);
            foreach (var arm in speeds) armSpeeds[arm.Key] = oneLevel ? level : Median(arm.Value);

            var counts = new Dictionary<string, int>();
            foreach (var round in state)
            foreach (var slot in round.Slots)
            {
                var (status, reason) = Status(round, slot.Key, slot.Value, armSpeeds, oneLevel);
                counts.TryGetValue(slot.Key, out var count);
                counts[slot.Key] = status == "rejected" ? count : count + 1;
                if (write) Write(slot.Value.Record, status, reason);
            }
            var fewest = counts.Count > 0 ? int.MaxValue : 0;
            foreach (var count in counts.Values) fewest = Math.Min(fewest, count);
            return fewest;
        }

        static (string status, string reason) Status(Judged round, string arm, Slot slot, Dictionary<string, double> armSpeeds, bool oneLevel)
        {
            if (round.Speed == null) return ("unmonitored", null);
            if (!slot.Read) return ("rejected", "the fill read no speed in this slot");
            var unsteady = slot.Deviation / slot.Median;
            if (unsteady > Tolerance)
                return ("rejected", $"its speed deviated by {unsteady:P1} from its median: the clock moved within the slot");
            var armSpeed = armSpeeds[arm];
            if (!Agrees(slot.Median, armSpeed, oneLevel ? LevelTolerance : Tolerance))
                return ("rejected", $"its speed lay {slot.Median / armSpeed - 1d:+0.0%;-0.0%} from {(oneLevel ? "the state's level" : "its arm's speed in this state")}");
            return ("counted", null);
        }

        static double Level(List<double> speeds)
        {
            var level = 0d;
            var most = 0;
            foreach (var candidate in speeds)
            {
                var near = 0;
                foreach (var other in speeds)
                    if (Agrees(other, candidate, LevelTolerance)) near++;
                if (near <= most) continue;
                most = near;
                level = candidate;
            }
            return level;
        }

        static double Level(Dictionary<string, List<double>> speeds)
        {
            var all = new List<double>();
            foreach (var arm in speeds.Values) all.AddRange(arm);
            return Level(all);
        }

        static void Write(JObject slot, string status, string reason)
        {
            var clock = new JObject { ["status"] = status };
            if (reason != null) clock["reason"] = reason;
            slot["clock"] = clock;
        }

        double? StateSpeed()
        {
            var speeds = new List<double>(state.Count);
            foreach (var round in state)
                if (round.Speed is { } speed) speeds.Add(speed);
            return speeds.Count > 0 ? Median(speeds) : null;
        }

        static Judged Read(JObject round, Func<JToken, JToken> speed)
        {
            var judged = new Judged();
            var medians = new List<double>();
            foreach (var entry in (JObject)round["slots"])
            {
                var slot = new Slot((JObject)entry.Value, speed(entry.Value));
                judged.Slots[entry.Key] = slot;
                if (slot.Read) medians.Add(slot.Median);
            }
            judged.Speed = medians.Count > 0 ? Median(medians) : null;
            round["clock"] = new JObject { ["speed"] = judged.Speed is { } value ? Math.Round(value, 4) : JValue.CreateNull() };
            return judged;
        }

        static bool Agrees(double value, double reference, double tolerance = Tolerance) => Math.Abs(value / reference - 1d) <= tolerance;

        static double Median(List<double> values)
        {
            values.Sort();
            var middle = values.Count / 2;
            return values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2d;
        }

        readonly struct Slot
        {
            internal readonly JObject Record;
            internal readonly bool Read;
            internal readonly double Median;
            internal readonly double Deviation;

            internal Slot(JObject record, JToken speed)
            {
                Record = record;
                Read = speed is JObject summary && summary["median"] != null;
                Median = Read ? (double)speed["median"] : 0d;
                Deviation = Read ? (double)speed["mad"] : 0d;
            }
        }

        sealed class Judged
        {
            internal readonly Dictionary<string, Slot> Slots = new();
            internal double? Speed;
        }
    }
}
