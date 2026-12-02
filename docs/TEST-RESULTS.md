# v1.4.10-fairplay.2 validation

The local build with the new compatibility guard passed a game test on CS2 build 2000951. The guard was tested with an unrelated build number and the exact audited binaries, then with a missing and a changed required DLL. The public installer was tested on a disposable v1.4.10 installation for acceptance of an unrelated build number with matching binaries, rejection of a changed binary, rollback, reinstall and restoration. The public build keeps detailed diagnostics off by default.

The five affected public modules were rebuilt. The remaining three managed DLLs are carried forward byte-for-byte from v1.4.10-fairplay.1. Exact public DLLs were not separately play-tested.
