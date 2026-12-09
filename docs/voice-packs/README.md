# Pacotes de voz

Um pacote (`.rspack`) é um zip com:
- o `pack.json` (manifesto: id, nome, idioma, tipo `tts` ou `human`, se o rádio já vem gravado);
- um clipe `.rsop` (Opus mono, 48 kHz) por variação de cada frase do [catálogo](../../catalog/spotter.json).

Gravação humana e TTS usam o mesmo formato e as mesmas chaves.

## Pacotes TTS oficiais

| Pacote | Voz | Idioma | Licença da voz |
|---|---|---|---|
| `ptbr-piper-faber` | [pt_BR-faber-medium](https://huggingface.co/rhasspy/piper-voices/tree/main/pt/pt_BR/faber/medium) | pt-BR | CC0 (model card) |
| `en-piper-joe` | [en_US-joe-medium](https://huggingface.co/rhasspy/piper-voices/tree/main/en/en_US/joe/medium) | en-US | CC0 (model card) |

Licenças, verificadas em 2026-11-30 nos model cards:
- **CC0, liberadas:** `pt_BR-faber`, `pt_BR-cadu`, `pt_BR-jeff` e `en_US-joe` (dataset OHF-Voice/voice-datasets).
- **Não usar:** `en_US-ryan`, que é **CC BY-NC-SA 4.0** e proíbe uso comercial.
- **Base do Faber:** ele é um ajuste fino da base `hifi_tts_92`, cuja licença não foi conferida separadamente. Confirme antes de uma distribuição comercial.

O Piper roda **só aqui, na geração dos pacotes**. O app distribui apenas os áudios gerados, nunca o Piper.

## Gerar os pacotes TTS

As vozes atuais foram treinadas com o Piper novo (pacote Python `piper-tts`, projeto OHF-Voice/piper1). O executável `piper.exe` de 2023 não as aceita: ele falha com `"aɪ" is not a single codepoint`.

```powershell
# Python 3.12 isolado (o onnxruntime ainda não tem pacote para versões muito novas do Python)
python -m pip install uv
uv venv --python 3.12 piper-env
uv pip install --python piper-env\Scripts\python.exe piper-tts

# Modelos: baixe .onnx e .onnx.json de https://huggingface.co/rhasspy/piper-voices
packtool tts   pt-BR piper-env\Scripts\python.exe pt_BR-faber-medium.onnx wav\pt-BR --velocidade 0.9
packtool build wav\pt-BR ptbr-piper-faber.rspack --id ptbr-piper-faber --nome Faber --idioma pt-BR --tipo tts
packtool ouvir ptbr-piper-faber.rspack spotter.car_
```

O `build` faz o tratamento do áudio:
- converte para 48 kHz;
- corta o silêncio do início e do fim, para o aviso sair na hora;
- normaliza para −16 LUFS (ITU-R BS.1770), com pico de no máximo −1 dBFS;
- codifica em Opus;
- ignora o arquivo cuja chave não está no catálogo e o lista no fim;
- valida a cobertura contra o catálogo.

O tratamento fica no `PackBuilder` (`RaceSpotter.Audio.Packs.Building`), o mesmo que o app usa para montar pacotes de terceiros (ADR-010). Por isso o PackTool e o app geram o mesmo pacote. `--autor`, `--licenca` e `--credito` gravam no `pack.json` os textos opcionais que o app exibe (RN-59).

> **Acentos:** o PackTool envia o texto ao Python em UTF-8 e define `PYTHONUTF8=1`. Sem isso, o Python no Windows lê a entrada em cp1252, "Três" vira "TrÃªs" e a voz fala errado. Isso foi detectado porque as frases acentuadas saíam com o dobro da duração.

Os pacotes gerados ficam em `artifacts/packs/`, fora do git, e são publicados como assets da release.
