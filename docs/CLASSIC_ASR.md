# Распознавание речи в Classic / Speech recognition in Classic

Откройте «Видео» → «Распознавание речи и OCR» → «Аудио в текст». Выберите язык записи, затем движок и модель. Если модель отсутствует, загрузите её в окне распознавания. Для короткой проверки достаточно фрагмента с чистой речью.

Open Video → Speech recognition and OCR → Audio to text. Choose the spoken language, engine and model. Download the model from the recognition window if needed. Start with a short clip of clear speech.

| Язык / Language | Движок / Engine | Модель / Model |
|---|---|---|
| Русский / Russian | Crisp ASR GigaAM | gigaam-multilingual-v2-e2e-rnnt-q8_0 |
| Испанский / Spanish | Whisper CPP | large-v3-turbo-q5_0 |
| Датский / Danish | Crisp ASR Qwen3 | rumble-2-flash-q8_0 |

Для русского также можно попробовать Parakeet Ultra. Это отправные варианты из рекомендаций RC8. Сравните точность имён, чисел и границ фраз на своём материале. Установщик не загружает модели автоматически.

Parakeet Ultra is another option for Russian. These RC8 recommendations are starting points. Compare names, numbers and timing on your own recording. The installer does not download speech models automatically.


### Другие варианты RC8 / RC8 alternatives

Для испанского языка попробуйте Crisp ASR Cohere `cohere-transcribe-2-q8_0`. На 12 латиноамериканских записях оригинальный проект получил долю ошибок по словам (WER) 2,1 % для Whisper CPP и 2,4 % для Cohere. Для датского языка можно выбрать Parakeet Ultra ради скорости или Canary.

For Spanish, Crisp ASR Cohere `cohere-transcribe-2-q8_0` is an alternative. The [upstream RC8 comparison](https://github.com/SubtitleEdit/subtitleedit/blob/v5.5.0-rc8/docs/features/speech-to-text.md) reported 2.1% word error rate for Whisper CPP and 2.4% for Cohere on 12 Latin American clips. For Danish, try Parakeet Ultra for speed or Canary.
