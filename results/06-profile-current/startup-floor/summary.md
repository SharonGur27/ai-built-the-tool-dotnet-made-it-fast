# Benchmark summary (2026-12-09T08:35:12.9471363+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=9 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| cur-help | 305.6 | 286.6 | 367.2 | 62.5 | 23.9 | d3810fb121b5 | 0 |
| cur-empty | 318.4 | 299.6 | 402.3 | 78.1 | 27.3 | e3b0c44298fc | 0 |
| muxer-dll-help | 265.8 | 244.3 | 347.9 | 46.9 | 22.6 | d3810fb121b5 | 0 |
| cmd-exit | 19.0 | 17.8 | 27.5 | 15.6 | 9.8 | e3b0c44298fc | 0 |
