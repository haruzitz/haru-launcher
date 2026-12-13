<p align="center"><img src="icon.png" width="104" alt="Haru Launcher"></p>

# Haru Launcher

**Your builds, your saves, one place to play.**  
**Suas builds, seus saves, um só lugar para jogar.**

[**Download for Windows x64**](https://github.com/haruzitz/haru-launcher/releases/latest/download/HaruLauncherSetup.exe) · [Releases & SHA-256](https://github.com/haruzitz/haru-launcher/releases/latest) · [Discord](https://discord.gg/YRrU96Wbh9) · [Português](#português) · [Report a problem](https://github.com/haruzitz/haru-launcher/issues)

![Haru first launch](welcome.png)

## English

Switching between GTA VI compatibility builds should not mean setting up your game from scratch every time. Point Haru to your existing game files once, then choose a build on the home screen. The game stays where you put it.

### What you can do

- **Compare before installing.** Browse BuildWatch and PortWatch separately, preserving each site's ranking. Hardware suggestions are estimates. Benchmark results come from measurements.
- **Keep your progress.** Back up saves and transfer them between supported builds with a backup of the destination. Roll back a managed update when a previous version is available.
- **Manage memory on Home.** Review available RAM, game usage and the session peak. Optional cleanup only targets supported minimized apps during sustained low memory. It cannot guarantee higher FPS.
- **Review default mods before Play.** TrueKeys modifies the shared game folder and preserves the original FidelityFX loader. Compatible LARP builds also receive ScriptHook VI, Native Settings and controller icons for offline play. Turn off automatic installation on Home to skip adding missing mods. This does not uninstall existing mods.
- **Make each build yours.** Filter mods, manage local plugins, export graphics presets and share key bindings. Support depends on the selected build.
- **Prepare before playing.** Compatible Clancy and LarpCity variants can precompile previously recorded pipelines in a separate Windows desktop. Haru shows the queue progress and elapsed time. Keep Haru open.
- **Measure the difference.** Benchmark Clancy or import compatible CSV measurements for other builds. Compare FPS, frame times and memory use under the same conditions.

### First launch

1. Use 64-bit Windows 10 or 11 with .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Download **HaruLauncherSetup.exe** above. Choose a writable folder and keep the desktop shortcut selected if desired.
2. At **Where is GTA VI installed?**, choose **Browse files** and select **game_scarlett_master.exe**, paste its local folder, or choose **Search this PC**. Search checks common locations on fixed drives. Confirm the path. You can skip this step and return via **Game settings → Game folder**.
3. Open **Builds**, choose a compatible release and install it. Return to **Home**, select it and click **Play**. New builds may need a first session to record a pipeline list.
4. Open **Preferences** to change the language, theme, sounds and motion. English is the default. Some technical messages and community content may remain in Portuguese.

### Updates and privacy

Installed copies check for launcher updates on startup and every six hours. You choose when to install. Haru checks the signed update manifest and installer SHA-256. This is separate from Windows Authenticode. The installer is not Authenticode-signed. Download only from this repository. The game path is stored locally in game/game.json. The app contacts GitHub and community catalogs for releases and metadata. Third-party builds and plugins run code on your machine. Review their sources before installing.

To report a problem, include your Windows version, GPU, launcher version, build name and reproduction steps. Remove private paths and personal information from logs. Never attach game files or saves.

## Português

Troque de build sem reconfigurar o jogo a cada tentativa. Indique onde estão seus arquivos, escolha a build na tela inicial e jogue. Os arquivos do jogo continuam na pasta original.

### Recursos

- **Escolha sua build.** Compare os rankings do BuildWatch e do PortWatch. A recomendação por hardware é uma estimativa. O benchmark usa medições reais.
- **Proteja seus saves.** Crie backups, transfira dados entre builds compatíveis com cópia automática do destino e volte à versão anterior quando houver uma atualização gerenciada com backup.
- **Acompanhe a RAM no Início.** Veja memória disponível, uso do jogo e pico da sessão. A limpeza automática opcional atua em apps minimizados compatíveis quando há pouca memória por um período prolongado. Não há garantia de aumento de FPS.
- **Revise os mods padrão antes de jogar.** TrueKeys altera a pasta compartilhada do jogo e preserva a DLL original do FidelityFX. Builds LARP compatíveis também recebem ScriptHook VI, Native Settings e ícones para jogar offline. Desative a instalação automática no Início para impedir novas instalações. Isso mantém os mods já instalados.
- **Personalize.** Filtre mods, gerencie plugins locais e exporte presets gráficos e atalhos. Os recursos variam conforme a build.
- **Prepare os pipelines.** Versões compatíveis de Clancy e LarpCity podem pré-compilar listas já registradas em uma área de trabalho separada. Acompanhe o progresso da fila e o tempo decorrido. Mantenha o Haru aberto.
- **Compare resultados.** Rode o benchmark do Clancy ou importe medições CSV compatíveis de outras builds para comparar FPS, estabilidade e memória.

### Como começar

1. Use Windows 10 ou 11 de 64 bits com .NET Framework 4.8 e [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/). [Baixe o instalador](https://github.com/haruzitz/haru-launcher/releases/latest/download/HaruLauncherSetup.exe), escolha uma pasta com permissão de escrita e mantenha marcada a opção do atalho se quiser.
2. Na primeira abertura, use **Browse files** e selecione **game_scarlett_master.exe**, cole a pasta ou clique em **Search this PC** para buscar nos locais comuns dos discos locais. Confirme a pasta. Para configurar depois, use **Not now**.
3. Em **Preferences → Language**, selecione **Português**. Para mudar o caminho, use **Ajustes do jogo → Pasta do jogo**.
4. Instale uma build compatível em **Builds**, selecione-a em **Início** e clique em **Jogar**. Uma build nova pode precisar de uma primeira sessão para registrar os pipelines.

### Atualizações e privacidade

O Haru instalado verifica atualizações ao abrir e a cada seis horas. Você confirma a instalação. O app verifica a assinatura do manifesto e o SHA-256 do pacote. O instalador ainda não possui assinatura Authenticode do Windows. Baixe apenas deste repositório. O caminho do jogo fica salvo localmente em game/game.json. O Haru consulta GitHub e catálogos da comunidade. Revise a procedência das builds e mods antes de executá-los.

Ao relatar um problema, informe Windows, GPU, versão do Haru, build e passos para reproduzir. Remova caminhos pessoais dos logs e não anexe arquivos do jogo nem saves.

---

**Independent, unofficial project by haruzitz.** No affiliation with Rockstar Games or Take-Two. No game files, builds, keys or mods included. Use your own authorized files. This repository distributes binaries and documentation. All rights reserved for original Haru code and materials. Third-party rights and notices remain with their respective owners.

**Projeto independente e não oficial de haruzitz.** Sem vínculo com Rockstar Games ou Take-Two. Não inclui jogo, builds, chaves ou mods. Use arquivos que você tenha autorização para utilizar. Este repositório distribui binários e documentação. Direitos reservados sobre o código e materiais originais do Haru. Os direitos de terceiros permanecem com seus respectivos titulares.
