# LightSide Benchmark: building blocks for authors

Use these for every measurement in the packages; a stopwatch around a loop answers a different question.

| You need | Use | Contract to respect |
| --- | --- | --- |
| Compare variants fairly within one launch | `BenchmarkRounds.RunFrames`, `RunOneShots` | |
| Read the CPU time of frames | `BenchmarkFrameSampler`, `BenchmarkFrameProbe` | |
| Garbage of a frame | `BenchmarkFrameAllocation` | Development players and the editor only |
| Managed allocations in a release player | `BenchmarkObjectAllocation` | IL2CPP only |
| CPU time of the whole process | `BenchmarkProcessCpu` | Android and iOS only |
| Memory of the process | `BenchmarkProcessMemory`, `BenchmarkMemoryCounters.Settle` | |
| Notice heat and clock changes | `BenchmarkThermal.Read`, `BenchmarkClock` | |
| Median, spread and other statistics | `BenchmarkStatistics.Summarize` | |
| Wait until the numbers settle | `BenchmarkSteadyState` | |
| Options from the command line or an Android intent | `BenchmarkLaunch.Has`, `Value` | |
| Clean up after a case without losing its first failure | `BenchmarkCleanup.Capture` | |
| Add a suite of your own | `IBenchmarkSuite` | |
