# Benchmark summary (2026-12-09T08:45:47.7476032+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=9 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| e2-net11-real | 1119.0 | 1054.6 | 1295.6 | 4593.8 | 214.3 | 647994b5ee74 | 1 |
| e3-net11-real | 1110.1 | 1005.7 | 1211.3 | 4296.9 | 207.6 | 647994b5ee74 | 1 |
| e2-net11-synth | 586.0 | 523.1 | 701.0 | 1109.4 | 49.7 | ed2c7941b116 | 1 |
| e3-net11-synth | 536.0 | 511.2 | 726.4 | 843.8 | 45.2 | ed2c7941b116 | 1 |
