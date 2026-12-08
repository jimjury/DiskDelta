# 1.0.0 validation

Validated on Windows 10 x64 with .NET Framework 4.8. Windows 11 is an intended target, but was not available for a separate machine test.

- 24 engine checks: real-file additions, growth, shrinkage, removal, metadata changes, directory aggregation, Unicode, paths over 260 characters (including a long scan root), compressed snapshot serialization, no-overwrite behavior, cancellation, incomplete coverage, computer/volume identity checks, CSV escaping, history exclusion, and real NTFS directory junctions.
- 21 WinForms checks: consecutive scans, automatic comparison, history loading, path/type filters, numeric sorting, large-file and directory tabs, cancellation recovery, directory drill-down, extension summaries, linked filters, rendered screenshots, and minimum window layout.
- Read-only system-drive scan: 901,847 entries, including 729,072 files; 712 explicit coverage/skipped entries. These are local validation counts, not shipped scan data.
- Real large-snapshot UI load, self-comparison, rendering and search completed successfully. Observed runtime about 21 seconds and working set about 1.1 GiB before the same-snapshot load optimization. Memory and duration vary substantially with the number of paths and available hardware. Full scans of very large disks can use significant RAM.

Snapshots, private file paths, screenshots of the real disk, and test fixtures are excluded from the public source repository and portable release ZIP. The application does not delete scanned files. Tests create and mutate only their own fixtures under `test-output`.

Run `./build.ps1 -Test` for automated regression checks. Optionally run `./build.ps1 -LargeData <snapshot-directory>` against local history for the large-snapshot UI smoke test; this requires a Windows desktop session.
