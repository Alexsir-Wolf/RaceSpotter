# RaceSpotter

<!-- contexto-sdd:start -->

## Resumo

App de tray para Windows que avisa por voz, em pt-BR, quando há um carro ao lado do piloto no simulador ("Carro na esquerda!", "Tá limpo!"). Lê a telemetria da memória compartilhada do jogo e toca frases pré-decodificadas, sem alocar no caminho crítico. Open source (MIT), um mantenedor, custo zero.

## Stack

- **Linguagem:** C# / .NET 10 (`global.json`: SDK 10.0.100), publicado em NativeAOT (`win-x64`)
- **Interface:** Avalonia 12 montada em código, sem XAML (ADR-006)
- **Áudio:** WASAPI própria com COM gerado em compilação (ADR-004)
- **Distribuição:** Velopack (`vpk`) e releases públicas do GitHub (ADR-007)
- **Testes:** xUnit v3 em Microsoft.Testing.Platform; BenchmarkDotNet em `tests/RaceSpotter.Benchmarks`
- **CI:** GitHub Actions (`.github/workflows/ci.yml` e `release.yml`)

## Comandos

```powershell
# Build
dotnet build RaceSpotter.slnx -c Release

# Testes
dotnet test --solution RaceSpotter.slnx -c Release

# Publicar o app (NativeAOT; aviso de trimming/AOT vira erro)
dotnet publish src/RaceSpotter.App/RaceSpotter.App.csproj -c Release -r win-x64 -o artifacts/publish/app

# Versão do build da CI (PowerShell 7)
./.github/scripts/ci-version.ps1 -SelfTest

# Assinatura em duas passadas do vpk (PowerShell 5.1 ou 7)
powershell -ExecutionPolicy Bypass -File .github/scripts/vpk-sign.ps1 -SelfTest
powershell -ExecutionPolicy Bypass -File .github/scripts/vpk-verify.ps1 -SelfTest

# Medir CPU e memória do processo (PowerShell 5.1 ou 7)
powershell -ExecutionPolicy Bypass -File tools\measure-process.ps1 -Seconds 60 -Label "tray"
```

- **Nesta máquina:** o Controle de Aplicativo do Windows bloqueia as DLLs de teste (0x800711C7) e a compilação do App. Os testes rodam pela CI (`gh workflow run ci.yml --ref <branch>`). Não mexer na política do Windows.
- Não há `pwsh` local: o `-SelfTest` do `ci-version.ps1` só roda na CI.

## Convenções

- **Camadas:** `Core` não tem dependências; `Telemetry`, `Audio` e `Localization` dependem só do `Core`; `Runtime` compõe; `App` depende do `Runtime` (ADR-001).
- **Caminho crítico sem alocação:** telemetria → spotter → áudio usa `struct`, `Span<T>` e arrays pré-alocados. Sem LINQ, closures, `string` ou `async` no tick (ADR-002).
- **Guarda de alocação:** cada adaptador de jogo tem `Read_nao_aloca_memoria` e um benchmark, e é registrado em `AllocationGuardTests` (a CI falha sem isso).
- **Um adaptador por jogo**, só leitura da memória compartilhada; o layout é reimplementado em C# a partir da fonte oficial (ADR-003). Headers dos SDKs nunca entram no repositório.
- **Textos da interface** só via `UiText`, com as chaves em pt-BR e en (a paridade é testada).
- **Decisão de UI testável:** a lógica sai do `App` para o `Runtime` (ex.: `SettingsPageState`, `AudioDeviceChoices`), porque o `App` não tem harness de teste.
- **Hardware fora do teste unitário:** fábrica (`Func<string?, IAudioOutput>`) e interfaces (`IAudioDeviceList`), com `internal` exposto por `InternalsVisibleTo` quando preciso.
- **Testes:**
  - Cenário do PRD: `CA_XX_descricao`. Teste de tela ou técnico não usa o prefixo `CA_`.
  - Booleano repassado ou condição composta: testar os dois valores, ou cada operando isolado.
  - Testes com estado global (memória compartilhada, eventos do Windows) em coleção sem paralelismo; memória sintética com nome por GUID.
  - Scripts da CI têm modo `-SelfTest` com casos fixos.
- **Commits:** Conventional Commits em pt-BR, com trailer `Refs: T-XX, CA-XX`. Sem linha de coautoria do Claude.
- **Configurações:** `settings.json` tem campo de formato; mudança de formato exige migração no `Load()` e teste com um arquivo da versão anterior.

## Restrições

- Windows 10/11 x64 apenas.
- Telemetria só pelas interfaces de memória compartilhada que cada jogo publica, apenas leitura.
- Vozes só com licença que permita redistribuição (CC0).
- Custo zero: sem servidor nem serviço pago. Assinatura pelo plano grátis da SignPath Foundation.
- Nada sai da máquina, exceto a checagem de atualização no GitHub.
- `docs/engenharia-reversa` nunca vai para o repositório.

## Segurança e desempenho

- Catálogo: `stacks/dotnet/boas-praticas` — exceto nenhum
- Metas da 0.1.0 (ADR-002): aviso em até 30 ms (p99), 0 B por frame, CPU abaixo de 1% de um núcleo no tray.

## Documentação

- **Arquitetura e ADRs:** `docs/architecture/proposta-arquitetural.md` e `docs/architecture/adrs/`
- **PRD:** `docs/prds/` (RN-XX, CA-XX)
- **Interface:** `docs/prototype/` (UI-XX e estados)
- **Plano:** `docs/plans/` (T-XX e status)
- **Reviews:** `docs/reviews/` (R-XX)
- **Telemetria por jogo:** `docs/telemetry/`
- **Testes manuais e desempenho:** `docs/testes/`
- **Notas de release:** `docs/notas-de-versao/<versão>.md` (obrigatório antes da tag; vira o texto da release)
- **Ideias:** `docs/backlog.md`

## Definition of Done

- Critérios de aceite da tarefa verificados e CI verde (build, testes, publicação AOT).
- Caminho crítico continua com 0 B por frame.
- Review sem Bloqueante, com o relatório em `docs/reviews/`.
- Textos novos em pt-BR e en.
- Item novo no roteiro manual (`docs/testes/manual.md`) quando o comportamento só puder ser conferido com jogo ou hardware.
- Documentação atualizada (README, ADR, SPEC-UI) quando a tarefa mudar o que eles descrevem.

## Como trabalhar neste projeto

1. Pegue a próxima tarefa de `docs/plans/PLAN-*.md` com `Status: Pendente` e todas as dependências `Concluído`.
2. Leia a tarefa inteira e abra os RN, CA, ADR e UI que ela cita.
3. Respeite os pontos de validação humana do plano.
4. Uma tarefa por vez, na branch `task/PLAN-XXX-T-XX`. Atualize o `Status:` (`Em andamento` → `Concluído`, ou `Bloqueado` com o motivo em `Bloqueio:`).
5. Integre na `main` só depois da review sem Bloqueante. A publicação é por PR com merge squash.

<!-- contexto-sdd:end -->

<!-- Conteúdo abaixo desta linha é mantido manualmente. -->
