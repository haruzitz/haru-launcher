## Six Apples Launcher v1.0.42

**English**

Six Apples Launcher is now unified into a single open-source public repository (`haruzitz/haru-launcher`) with full C# / WebView2 / UI source code, automated regression tests, and signed Windows x64 releases (`SixApplesLauncherSetup.exe`):

- **Updated Branding & Official Installer:** Renamed the official Windows x64 installer to `SixApplesLauncherSetup.exe` and cleaned remaining legacy text across the app and docs (with seamless automatic updates from previous versions).

- **Real-Time Live Sync Engine:** Keeps saves, mods, graphics settings, controls, and achievements synchronized automatically across every installed GTA VI PC port.
- **Universal 1-Click Port & Mod Management:** Full support for **BuildWatch**, **PortWatch VI**, **actiVIty**, **Kelvaroq**, and **GTA6-Mods.fr** (`.zip`, split `.zip.001..N`, `.7z`, `.rar`, portable `.exe`, Gitea/Forgejo & HTTP 308 mirrors), plus **"Update all"** batch updates and GitHub API rate-limit fallback.
- **Fast Multi-Threaded Pipeline Pre-Compilation:** Safe hardware-capped shader/pipeline warmup (`Essential`, `Full`, `Shaders-Only`), cross-port discovery list seeding, Kelvaroq CLI support, and live ETA display.
- **VISE v0.7.1 + Deadlock Shield & Crash Doctor:** Upgrades bundled VISE to `v0.7.1`, automatically shields the deadlocking GTA VI `1.0.2.1` native `TASK::IS_PED_IN_WRITHE` (`0xD91829BF21492ADE`), tightens 8 GB GPU VRAM budgets, and adds watchdog deadlock & `0xC00000FD` diagnostics to Crash Doctor.
- **Smart Session Optimizer & Local Achievements:** Discord-safe RAM/Standby cleaner, GPU-tuned presets, and Steam/PS5/Xbox-style achievements with interactive Leonida map (`F7`).

**Português**

O Six Apples Launcher agora está unificado em um único repositório público com código-fonte completo (`haruzitz/haru-launcher`), suíte de testes automatizados e instalador Windows x64 assinado (`SixApplesLauncherSetup.exe`):

- **Instalador Oficial & Marca Atualizada:** o instalador Windows x64 oficial agora se chama `SixApplesLauncherSetup.exe` e todas as referências restantes ao nome antigo foram atualizadas, mantendo atualização automática contínua para versões anteriores.

- **Vínculo em Tempo Real (Live Sync):** mantém saves, mods, gráficos, controles e conquistas sincronizados automaticamente entre todos os ports instalados.
- **Instalador Universal & "Atualizar tudo" em Mods:** suporte completo para **BuildWatch**, **PortWatch VI**, **actiVIty**, **Kelvaroq** e **GTA6-Mods.fr** (`.zip`, `.zip.001..N`, `.7z`, `.rar`, `.exe` portátil e mirrors Gitea), além de botão para atualizar todos os mods com 1 clique e fallback contra `403` do GitHub.
- **Pré-compilação Acelerada de Shaders/Pipelines:** modos `Essencial`, `Completo` e `Só shaders`, limite seguro de threads para AMD/NVIDIA, reaproveitamento seguro de listas entre ports, suporte ao `kelvaroq-cli.exe` e estimativa de tempo (ETA).
- **VISE v0.7.1 + Escudo Anti-Deadlock & Crash Doctor:** runtime VISE `0.7.1`, proteção automática contra travamento na native `TASK::IS_PED_IN_WRITHE` (`0xD91829BF21492ADE`), ajuste de VRAM em placas de 8 GB e diagnósticos completos no Crash Doctor.
