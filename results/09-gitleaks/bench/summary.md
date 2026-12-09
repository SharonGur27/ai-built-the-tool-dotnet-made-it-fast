# Benchmark summary (2026-12-09T09:41:16.7467962+02:00)
machine=<host> cpus=16 os=Microsoft Windows 10.0.26300 power=AC battery=100%
runs=9 warmup=1 (interleaved round-robin), mutex=Local\NetConf2026Benchmarks

| variant | median wall ms | min | max | median cpu ms | median peak WS MB | stdout sha256 (distinct) | exit |
|---|---:|---:|---:|---:|---:|---|---|
| A-gitleaks-real | 7226.6 | 6736.2 | 7601.1 | 20140.6 | 67.8 | ba1e2734aee8 74c53b270ebc | 1 |
| B-baseline-real | 3700.0 | 3289.3 | 4040.6 | 3187.5 | 234.2 | 647994b5ee74 | 1 |
| C-final-real | 1257.1 | 1202.7 | 1400.4 | 5328.1 | 175.6 | 647994b5ee74 | 1 |
| D-aot-real | 972.2 | 947.4 | 1034.7 | 5609.4 | 190.2 | 647994b5ee74 | 1 |
| A-gitleaks-synth | 1351.7 | 1303.2 | 1484.4 | 5390.6 | 65.3 | 5d2cf76444dc d39ddfbd302d c915efe8ff79 b982269ff784 80bb5941f0ef 622f69f43a0b 7bd60f7e707b a7129486ae22 d90ff950af51 ce7f0eb25cbb | 1 |
| B-baseline-synth | 960.7 | 897.1 | 1110.6 | 734.4 | 46.6 | ed2c7941b116 | 1 |
| C-final-synth | 608.5 | 559.5 | 695.8 | 1234.4 | 49.3 | ed2c7941b116 | 1 |
| D-aot-synth | 320.4 | 297.8 | 339.9 | 1093.8 | 29.1 | ed2c7941b116 | 1 |
| A-gitleaks-empty | 392.7 | 361.5 | 414.0 | 234.4 | 45.3 | 37517e5f3dc6 | 0 |
| B-baseline-empty | 328.5 | 299.0 | 371.2 | 78.1 | 27.0 | e3b0c44298fc | 0 |
| C-final-empty | 341.2 | 300.3 | 422.6 | 78.1 | 27.4 | e3b0c44298fc | 0 |
| D-aot-empty | 77.1 | 68.1 | 86.0 | 15.6 | 9.9 | e3b0c44298fc | 0 |
