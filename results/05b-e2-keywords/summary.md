# Benchmark summary (2026-12-09T08:29:25.3870381+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=9 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| base-net11-real | 3098.5 | 3012.3 | 4304.8 | 2515.6 | 234.6 | 647994b5ee74 | 1 |
| e1-net11-real | 1147.1 | 1108.2 | 1254.5 | 4765.6 | 310.1 | 647994b5ee74 | 1 |
| e2-net11-real | 1116.0 | 1081.1 | 1168.6 | 4656.2 | 167.3 | 647994b5ee74 | 1 |
| base-net11-synth | 898.6 | 828.5 | 1005.9 | 687.5 | 46.4 | ed2c7941b116 | 1 |
| e1-net11-synth | 580.2 | 544.2 | 609.2 | 1296.9 | 53.9 | ed2c7941b116 | 1 |
| e2-net11-synth | 572.2 | 527.6 | 611.9 | 953.1 | 49.7 | ed2c7941b116 | 1 |
