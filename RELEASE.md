## Six Apples (Haru Launcher) 1.0.10

**English**

Six Apples 1.0.10 introduces the **Smart Session Optimizer** — built specifically to eliminate progressive lag over long play sessions and genuinely reclaim RAM without ever closing Discord or your apps:

- **Real Multi-Stage RAM & Standby Cleaner (Discord & Voice Safe):** Trims cold working-set pages across all background child processes (Chromium/Edge/Steam/background apps without needing minimized top-level windows), flushes the Windows System File Cache, and purges Modified/Standby lists — keeping Discord voice/app and your active game 100% open and untouched.
- **Long-Session Anti-Lag Engine & VRAM Guard (`Auto Anti-Lag: ON` by default):**
  - Automatically computes `--card-budget` / `--stream-budget` and `LARP_KEPT_MIPS_MB` for your GPU (stopping 8 GB VRAM spillover into system RAM after exploring multiple areas).
  - Enables `LARP_DRIVER_CACHE_TRIM=1` (trims mapped driver shader cache views from RAM), `LARP_ARENA_KEEP=0` (decommits streamed world-chunk pages instead of accumulating them over time), `LARP_BG_ECORES=1`, `LARP_DSTORAGE_CACHE_GB=12`, and `CLANCY_SPARE_TRIM=1` + `mimalloc` purge on Clancy/LARP ports.
  - Pre-cleans RAM before launch, boosts the game to `AboveNormal` + `HighQoS` + `1ms` Windows timer resolution, puts Six Apples' own WebView2 processes into `EcoQoS` while in-game, stops watching `cache/pipelines/` blobs (eliminating 85,000+ file notifications during gameplay), and monitors pipeline/RAM growth every 10s.
- **New Optimizer Tab & Safe Temp Cache Cleaner:** Live telemetry dashboard (`Smart` / `Aggressive` / `Conservative` profiles) plus 1-click cleanup of `telemetrycache.dat` and stale temp files while protecting all compiled pipelines.

**Português**

O Six Apples 1.0.10 traz o novo **Otimizador de Sessão Longa**, focado em impedir quedas progressivas de FPS conforme o jogo acumula pipelines/cache e em limpar RAM de verdade sem nunca fechar o Discord:

- **Limpeza Real de RAM + Standby (Discord & Voz 100% Protegidos):** Reduz páginas inativas em todos os processos filhos em 2º plano (sem exigir janela minimizada), limpa o System File Cache e libera listas Modified/Standby do Windows — mantendo Discord, áudio/voz e o jogo abertos e intactos.
- **Engine Anti-Lag de Longa Sessão & VRAM Guard (`Auto Anti-Lag` ativado por padrão):**
  - Calcula automaticamente `--card-budget`, `--stream-budget` e `LARP_KEPT_MIPS_MB` para a sua placa de vídeo (evitando vazamento de VRAM para a RAM após carregar várias áreas/pipelines em placas de 6–8 GB).
  - Ativa `LARP_DRIVER_CACHE_TRIM=1` (corta acúmulo das visualizações do cache de driver na RAM), `LARP_ARENA_KEEP=0` (libera páginas de arenas de streaming antigas em vez de segurar memória), `LARP_BG_ECORES=1`, `LARP_DSTORAGE_CACHE_GB=12` e `CLANCY_SPARE_TRIM=1` + `mimalloc` nos ports compatíveis.
  - Prepara a RAM antes de abrir o jogo, aplica prioridade `Acima do Normal` + `Timer 1ms` no jogo, coloca os processos do próprio launcher em `EcoQoS` durante a partida, remove o monitoramento pesado em cima de 85 mil arquivos de `cache/pipelines` e monitora o crescimento de memória a cada 10 segundos.
- **Nova Aba Otimizar & Limpeza Segura de Cache Temp.:** Painel ao vivo com perfis (`Inteligente`, `Agressivo`, `Conservador`) e limpeza de `telemetrycache.dat` e temporários preservando 100% os pipelines compilados.
