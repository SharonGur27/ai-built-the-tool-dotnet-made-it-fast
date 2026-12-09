# Benchmark summary (2026-12-09T08:48:55.8660563+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=9 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| net10-real | 1296.8 | 1224.4 | 1353.1 | 5640.6 | 203.7 | 647994b5ee74 | 1 |
| net11-real | 1244.5 | 1200.3 | 1328.3 | 4703.1 | 218.1 | 647994b5ee74 | 1 |
| net10-synth | 669.2 | 633.5 | 765.5 | 1515.6 | 52.0 | ed2c7941b116 | 1 |
| net11-synth | 620.8 | 601.3 | 668.3 | 1156.2 | 49.6 | ed2c7941b116 | 1 |
| net10-empty | 391.8 | 377.0 | 425.7 | 78.1 | 27.8 | e3b0c44298fc | 0 |
| net11-empty | 362.4 | 337.1 | 454.4 | 78.1 | 27.6 | e3b0c44298fc | 0 |
