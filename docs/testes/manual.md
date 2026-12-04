# Roteiro de teste manual (CA-03)

Teste no jogo de verdade, feito pelo usuário. Cada item é ✅, ❌ ou "não se aplica", com anotações.

## Preparação

1. Instale o RaceSpotter (`RaceSpotter-win-Setup.exe`, artefato `racespotter-instalador` da CI) ou rode o zip portátil.
2. Confira o tray: o ícone do RaceSpotter aparece e o menu mostra "Aguardando um jogo".
3. Em **Voz e idioma**, ouça "Carro na esquerda!" e "Tá limpo!". A voz precisa estar clara, com o efeito de rádio.
4. Para os itens 1 a 3 da tabela abaixo, deixe o `rsrecorder` gravando em paralelo:
   ```
   dotnet rsrecorder.dll record lmu-teste.rsrec lmu
   ```
   A gravação permite reproduzir depois qualquer problema encontrado.

## Le Mans Ultimate

Sessão sugerida: corrida offline com 20 ou mais carros de IA, em pista mista (ex.: Spa ou Le Mans).

| # | Situação | Esperado |
|---|---|---|
| 1 | Abrir o LMU e entrar na pista | Em até 2 s o Painel mostra "Conectado ao Le Mans Ultimate" e ~60 Hz |
| 2 | Ficar parado no box / pit lane | Nenhum aviso |
| 3 | Sair do pit e acelerar (> 36 km/h) | Nenhum aviso sem carro por perto |
| 4 | Ser ultrapassado pela esquerda | "Carro na esquerda!", depois "Segura!" a cada ~3 s, depois "Limpo na esquerda!" logo depois de o carro passar |
| 5 | Ultrapassar um carro pela direita | "Carro na direita!" … "Limpo na direita!" |
| 6 | Carro de cada lado (largada, curva 1) | "Três lado a lado, você no meio!" |
| 7 | Dois carros do mesmo lado em faixas diferentes | "Dois na esquerda!" ou "Dois na direita!" |
| 8 | Fila indiana ao seu lado (um atrás do outro, mesma faixa) | Um único "Carro na esquerda!", sem "três lado a lado" |
| 9 | Rival rodando ou atravessado ao lado | Sem aviso falso |
| 10 | Rival entrando no pit lane ao seu lado | Ignorado (com a opção ligada) |
| 11 | Volta de formação | Silêncio |
| 12 | Replay ou câmera em outro carro | Silêncio |
| 13 | Falar "Testar voz" no tray e, logo depois, provocar um "Carro na esquerda!" | O spotter corta o teste na hora |
| 14 | Desligar o spotter no tray | Nenhum aviso até religar |
| 15 | "Silenciar por 10 minutos" | Silêncio; o tray mostra até quando |
| 16 | Fechar o LMU | Em até ~5 s o Painel volta a "Aguardando um jogo" |
| 17 | O radar do Painel durante o item 4 | O lado acende enquanto o carro está ao lado |
| 18 | Desempenho com o jogo rodando | Sem queda perceptível de FPS. O Gerenciador de Tarefas mostra o RaceSpotter abaixo de 1% de CPU |

### Dispositivo de saída (CA-30)

Precisa de um headset ou fone separado do dispositivo padrão do Windows.

| # | Situação | Esperado |
|---|---|---|
| 19 | Em **Áudio e rádio**, escolher o headset em "Dispositivo de saída" e provocar um aviso | O aviso sai no headset, e o som do jogo continua no padrão do Windows |
| 20 | Desconectar o headset com o app aberto e provocar um aviso | Em até ~2 s o áudio volta ao padrão do Windows, sem travar; ao reabrir **Áudio e rádio**, aparece o aviso de dispositivo indisponível |
| 21 | Reconectar o headset | Em até ~2 s os avisos voltam a sair nele |
| 22 | Escolher de novo "Dispositivo padrão do Windows" | Os avisos voltam ao padrão, e o aviso de dispositivo indisponível some |

### Atualização de um build da CI (CA-27)

Feito uma vez, na primeira release depois da T-27 (0.1.1).

| # | Situação | Esperado |
|---|---|---|
| 23 | Antes da tag, instalar o `RaceSpotter-win-Setup.exe` de um build da CI (versão `0.1.1-ci.N`, mostrada no resumo do run) | Instala e abre no tray |
| 24 | Publicar a release 0.1.1 e reabrir o app instalado no item 23 | O tray oferece instalar a 0.1.1 e, ao aceitar, o app reinicia nela |

### Assinatura e Smart App Control (CA-32)

Feito na primeira release assinada (T-28), num Windows 11 com o Smart App Control ligado.

| # | Situação | Esperado |
|---|---|---|
| 25 | Baixar o `RaceSpotter-win-Setup.exe` da release e ver as propriedades do arquivo, aba **Assinaturas digitais** | Assinatura válida da SignPath Foundation |
| 26 | Instalar pelo Setup.exe | O Smart App Control não bloqueia; o app abre no tray |
| 27 | Extrair o zip portátil e abrir o `RaceSpotter.exe` da raiz | Abre sem bloqueio |
| 28 | Na release seguinte, aceitar a atualização pelo tray | O `Update.exe` aplica a atualização sem bloqueio e o app reinicia na versão nova |

### Pontos de atenção (o que mais pode dar errado)

- **"Esquerda" e "direita" trocadas:** indica erro na conversão do rumo (`docs/telemetry/lmu.md`). Mande a gravação `.rsrec`.
- **Avisos atrasados ou "livre" cedo demais:** ajuste em **Spotter** (espera do "livre", confirmação de sobreposição) e anote os valores que funcionaram.
- **Avisos com o carro longe, ou nenhum com o carro colado:** as dimensões do carro em **Spotter** podem não bater com a categoria (Hypercar ~5 m).

## Automobilista 2, ACC e iRacing

Ficam pendentes até os adaptadores existirem (T022, T023, T025). Os itens 1 a 18 valem para eles também; no iRacing, a indicação de lado vem do próprio jogo.
