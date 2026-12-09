# Benchmark summary (2026-12-09T08:45:02.5220239+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=9 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| e2-net11-real | 1069.3 | 1025.5 | 1131.8 | 4171.9 | 216.7 | 647994b5ee74 | 1 |
| e3-net11-real | 1044.5 | 1000.4 | 1078.8 | 4265.6 | 210.5 | 647994b5ee74 | 1 |
| e2-net11-synth | 557.6 | 524.4 | 608.0 | 812.5 | 49.6 | ed2c7941b116 | 1 |
| e3-net11-synth | 528.5 | 492.5 | 573.5 | 953.1 | 45.0 | ed2c7941b116 | 1 |
