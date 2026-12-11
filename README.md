# Haru Launcher · Maintainer guide

This is the private source checkout. Read [AGENTS.md](AGENTS.md) before making changes. The [public release page](https://github.com/haruzitz/haru-launcher) contains the installer and the English and Brazilian Portuguese guide. Edit its content in release/public.

## Local build

On Windows x64, run .\build.ps1 in PowerShell. It compiles Haru Launcher.exe using the .NET Framework compiler and refreshes the Windows icon. The matching WebView2 SDK 1.0.2903.40 assemblies are in libs, with the x64 loader at the root. Install the WebView2 Runtime separately. Run the executable from this directory for development.

## Release

Use a feature branch for work in progress. In the signing checkout, a clean push of main to the private origin also publishes a signed installer through the public distribution repository. Read the release procedure and limitations in AGENTS.md before pushing. Avoid committing third-party files or personal paths. No game files are part of this project.
