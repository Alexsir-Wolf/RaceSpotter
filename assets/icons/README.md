# RaceSpotter — ícones (logo C, R de pista)

| Arquivo | Uso |
|---|---|
| `ico/racespotter.ico` | Ícone do executável. No `.csproj`: `<ApplicationIcon>racespotter.ico</ApplicationIcon>` |
| `ico/tray-escuro.ico` | `NotifyIcon` quando a barra de tarefas está no tema escuro |
| `ico/tray-claro.ico` | `NotifyIcon` quando a barra de tarefas está no tema claro |
| `png/` | App icon de 16 a 1024 px (site, instalador, loja) e símbolo em 512 px |
| `svg/` | Arquivos mestre editáveis |

Tema da barra de tarefas no Windows: `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`,
valor `SystemUsesLightTheme` (0 = escuro, 1 = claro).

Até 24 px os ícones usam uma versão do R alinhada ao pixel (traço de 2 px), para ficar nítida no tray.

## Cores
- Âmbar: `#FFB020` (fundo escuro) · `#B27B16` (fundo claro)
- Branco: `#E8ECF2` · Grafite: `#0B0E13` · Fundo do ícone: `#161B23`
- Nome: Space Grotesk Bold, maiúsculas, espaçamento 0.12–0.14em
