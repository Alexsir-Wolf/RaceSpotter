# Medição de desempenho (T-29, CA-31)

Feita pelo usuário na máquina de referência, com o build AOT instalado (`RaceSpotter-win-Setup.exe`, artefato `racespotter-instalador` da CI) e o jogo rodando. As metas são as do PRD:

- **RN-32:** CPU média abaixo de 1% de um núcleo com o jogo rodando.
- **RN-33:** memória residente (working set) abaixo de 150 MB com um pacote carregado.
- **RN-35:** pronto em até 1,5 s (medido na CI pelo `RACESPOTTER_STARTUP_PROBE`).
- **RN-30:** p99 ≤ 30 ms do pedido ao som (medido pelo `audioprobe`).

## Roteiro

O script `tools/measure-process.ps1` amostra o processo a cada segundo e imprime uma linha de tabela em Markdown, já com a conferência das metas. Rodar no PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File tools\measure-process.ps1 -Seconds 60 -Label "<situação>"
```

1. Abrir o LMU e entrar na pista (corrida offline com 20 ou mais carros de IA). Confirmar no tray "Conectado ao Le Mans Ultimate".
2. **Tray, jogo rodando:** sem abrir a janela, medir 60 s com `-Label "tray, jogo rodando"`.
3. **Janela aberta:** abrir as configurações no Painel e medir 30 s com `-Seconds 30 -Label "janela aberta no Painel"`.
4. **Depois de fechar:** fechar a janela, esperar 10 s (a limpeza roda 3 s depois de fechar) e medir 60 s com `-Label "depois de fechar a janela"`.
5. Repetir os itens 3 e 4 mais uma vez, para ver se a memória volta ao mesmo patamar.
6. Rodar o `audioprobe` (artefato da CI) e anotar o p99 e a interrupção.
7. Colar as linhas na tabela abaixo, com a data e a máquina.

## Resultados

Máquina de referência: _(CPU, RAM, GPU, Windows)_ — data: _(AAAA-MM-DD)_ — versão: _(ex.: 0.1.1-ci.N)_

| Situação | CPU % de um núcleo (média / pico) | Working set MB (média / pico) | Privados MB (média / pico) | RN-32 (< 1%) | RN-33 (< 150 MB) |
|---|---|---|---|---|---|
| _a medir_ | | | | | |

| Medição | Resultado | Meta |
|---|---|---|
| p99 do pedido ao som (`audioprobe`) | _a medir_ | ≤ 30 ms (RN-30) |
| Interrupção da fala | _a medir_ | ≤ 10 ms (RN-30) |
| Inicialização até o tray (resumo da CI) | _a medir_ | ≤ 1,5 s (RN-35) |

## Medições anteriores (build JIT, antes da T-29)

- 0,36% de CPU no tray.
- Cerca de 137 MB com os pacotes.
- Cerca de 265 MB, com 176 MB privados, depois de abrir a janela.
