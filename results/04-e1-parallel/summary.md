# Benchmark summary (2026-12-09T00:40:04.2784742+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=7 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| base-net11-real | 3436.0 | 3413.0 | 4122.9 | 2843.8 | 234.2 | 647994b5ee74 | 1 |
| e1-net11-real | 1276.0 | 1241.5 | 1313.7 | 5187.5 | 295.1 | 647994b5ee74 | 1 |
| base-net11-synth | 1004.1 | 953.5 | 1112.3 | 750.0 | 46.7 | ed2c7941b116 | 1 |
| e1-net11-synth | 662.6 | 641.5 | 670.5 | 1359.4 | 54.3 | ed2c7941b116 | 1 |
| e1-net11-startup | 391.8 | 361.2 | 413.6 | 109.4 | 27.2 | e3b0c44298fc | 0 |
