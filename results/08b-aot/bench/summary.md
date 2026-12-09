# Benchmark summary (2026-12-09T09:20:14.4138905+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=9 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| fd-real | 1330.2 | 1288.2 | 1594.8 | 5531.2 | 203.2 | 647994b5ee74 | 1 |
| aot-real | 1049.3 | 983.4 | 1167.7 | 5343.8 | 184.0 | 647994b5ee74 | 1 |
| fd-synth | 685.2 | 610.6 | 811.1 | 1312.5 | 49.7 | ed2c7941b116 | 1 |
| aot-synth | 353.9 | 330.1 | 389.1 | 1046.9 | 28.9 | ed2c7941b116 | 1 |
| fd-empty | 405.3 | 360.0 | 442.4 | 78.1 | 27.6 | e3b0c44298fc | 0 |
| aot-empty | 84.9 | 76.5 | 100.4 | 15.6 | 10.2 | e3b0c44298fc | 0 |
| fd-help | 373.6 | 308.3 | 431.2 | 62.5 | 24.0 | d3810fb121b5 | 0 |
| aot-help | 89.0 | 83.4 | 97.1 | 15.6 | 8.9 | d3810fb121b5 | 0 |
