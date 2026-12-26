# JIT PULSE 1.0.0 · Third-party notices

JIT STUDIO distributes the following unmodified third-party components separately from the JIT PULSE application code. Their own licenses govern those files. The binary distribution includes the license texts in `licenses/`. Using JIT PULSE does not require opening the source links.

## Mozilla Public License 2.0

Source code for the covered software is available free of charge from the following repositories at the revisions identified by the NuGet packages. Select **Code → Download ZIP** on the linked revision or check out that commit. See [MPL 2.0](licenses/MPL-2.0.txt).

| Component | Version | Source |
| --- | --- | --- |
| LibreHardwareMonitorLib | 0.9.6 | [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/3d331e3370efb858411f19511373eff65a218701) |
| DiskInfoToolkit | 1.1.2 | [Blacktempel](https://github.com/Blacktempel/DiskInfoToolkit/tree/25319eae5781e75bcf141e844ceab2afe94d40ea) |
| RAMSPDToolkit-NDD | 1.4.2 | [Blacktempel](https://github.com/Blacktempel/RAMSPDToolkit/tree/3b47b960e0830fef344624ad5e389675d5f0a1ce) |
| BlackSharp.Core | 1.0.7 | [Blacktempel](https://github.com/Blacktempel/BlackSharp/tree/c70b735c6cec123ee8a046ac4a0bc6c606f52cf0) |

See also [LibreHardwareMonitor third-party notices](licenses/LHM-notices.txt).

## Additional components

- HidSharp 2.6.4, James F. Bellinger. [Apache License 2.0](licenses/HidSharp.txt).
- .NET and Windows Desktop Runtime 10.0.16 for win-x64, including WPF and Windows Forms. [MIT](licenses/dotnet.txt), [Desktop license](licenses/desktop.txt), [runtime notices](licenses/dotnet-notices.txt).
- System.IO.Ports 10.0.3 and System.Management 10.0.3, Microsoft and .NET contributors. [MIT](licenses/dotnet.txt). The package graph also references System.IO.FileSystem.AccessControl 5.0.0 under MIT, provided on Windows by the runtime.
- Mono.Posix.NETStandard 1.0.0 including MonoPosixHelper, Microsoft and Mono contributors. See [Mono distribution license and exceptions](licenses/Mono.txt) for MIT and component-specific terms.

The source project's packages.lock.json records the dependency resolution. JitPulse.deps.json identifies deployed runtime assets.
