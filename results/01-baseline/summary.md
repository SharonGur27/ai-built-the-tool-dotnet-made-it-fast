# Benchmark summary (2026-12-09T00:14:48.8106799+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=7 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| base-net11-real | 4084.9 | 3793.0 | 5319.4 | 3578.1 | 234.4 | 647994b5ee74 | 1 |
| base-net10-real | 4499.4 | 4149.7 | 6316.0 | 3890.6 | 278.3 | 647994b5ee74 | 1 |
| base-net11-synth | 1043.7 | 1015.5 | 1402.2 | 796.9 | 46.7 | ed2c7941b116 | 1 |
| base-net10-synth | 1357.4 | 1210.7 | 1533.6 | 1140.6 | 52.9 | ed2c7941b116 | 1 |
| base-net11-startup | 410.9 | 390.3 | 451.1 | 109.4 | 27.1 | e3b0c44298fc | 0 |
| base-net10-startup | 401.7 | 384.9 | 480.9 | 78.1 | 27.3 | e3b0c44298fc | 0 |
