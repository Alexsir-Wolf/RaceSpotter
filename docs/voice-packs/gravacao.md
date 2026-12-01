# Guia de gravação para locutores

Como gravar um pacote de voz humana para o RaceSpotter.

## 1. Roteiro

```powershell
packtool script pt-BR roteiro.csv
```

O CSV tem três colunas: o **nome do arquivo** a salvar, a **chave** e a **frase**. Grave **cada linha em um arquivo próprio**, com exatamente o nome indicado (ex.: `spotter.car_left_1.wav`).

## 2. Como falar

- **Tom de rádio de corrida:** firme, claro e sem pressa. O piloto precisa entender com o carro a 250 km/h.
- **Curto e seco:** "Carro à esquerda." deve durar menos de 1,2 s. Não alongue o fim da frase.
- **Mesma energia em tudo:** avisos de spotter são informação, não emoção. Guarde a ênfase para "três lado a lado".
- **Variações:** quando a mesma chave tem várias frases, grave todas. O app sorteia entre elas para não ficar repetitivo.
- **Pronúncia natural** do português brasileiro, sem sotaque forçado de narrador.

## 3. Técnica

| Item | Recomendação |
|---|---|
| Formato | WAV, 48 kHz (ou 44,1 kHz), 16 ou 24 bits, mono |
| Microfone | Dinâmico ou condensador a 10–15 cm, com pop filter |
| Ambiente | Quarto silencioso e com pouco eco (cortinas e roupas ajudam) |
| Nível | Picos entre −12 e −6 dBFS; nunca clipar |
| Silêncio | ~0,3 s antes e depois de cada frase. O `build` corta automaticamente |
| Processamento | **Nenhum.** Não aplique compressão, EQ nem rádio. O app aplica o efeito de rádio em tempo real |

Se você **quiser** entregar o áudio já com efeito de rádio, avise. O pacote é montado com `--radio-gravado`, e o app não aplica o efeito de novo.

## 4. Montar e conferir

```powershell
packtool build pasta-dos-wavs meu-pacote.rspack --id ptbr-nome-locutor --nome "Nome do locutor" --idioma pt-BR --tipo human
packtool ouvir meu-pacote.rspack
```

O `build` informa a duração de cada frase, a cobertura do catálogo (o ideal é 100%) e avisa quando um aviso do spotter passa de 1,2 s.

## 5. Direitos

O locutor precisa ceder por escrito o direito de distribuir as gravações junto com o RaceSpotter. Combine isso antes de gravar.
