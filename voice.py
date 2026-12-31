"""One-shot local worker. JSON over stdio, no network and no audio files."""
import base64
import ctypes as C
import io
import json
import logging
from logging.handlers import RotatingFileHandler
import os
import re
import sys
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parent / "Speech"
TTS = ROOT / "Kokoro"
PRON = ROOT / "Pronunciation"


def engine(path):
    cfg = ort.SessionOptions()
    cfg.intra_op_num_threads = 4
    cfg.inter_op_num_threads = 1
    cfg.log_severity_level = 3
    return ort.InferenceSession(str(path), sess_options=cfg, providers=["CPUExecutionProvider"])


def phonemizer(accent):
    import espeakng_loader as loader
    dll = C.CDLL(loader.get_library_path())
    dll.espeak_Initialize.argtypes = [C.c_int, C.c_int, C.c_char_p, C.c_int]
    if dll.espeak_Initialize(2, 0, str(Path(loader.get_data_path()).parent).encode(), 0x8000) < 0:
        raise ValueError("英语读音词库无法加载。")
    if dll.espeak_SetVoiceByName(accent.encode()) != 0:
        raise ValueError("英语音色未载入。")
    dll.espeak_TextToPhonemes.restype = C.c_char_p
    return dll


def ipa_for(text, dll):
    chunks = []
    for phrase in re.findall(r"[^,.!?;:]+|[,.!?;:]", text):
        if phrase in ",.!?;:":
            chunks.append(phrase)
            continue
        ptr = C.c_char_p(phrase.encode())
        while ptr.value:
            raw = dll.espeak_TextToPhonemes(C.byref(ptr), 1, 2)
            if raw:
                chunks.append(raw.decode().strip())
    return re.sub(r"\s+([,.!?;:])", r"\1", " ".join(chunks)).strip()


def display_ipa(raw):
    # Keep the speech engine's internal Kokoro symbols out of learner-facing IPA.
    raw = raw.replace("ɹ", "r").replace("g", "ɡ").replace("ɫ", "l").replace("ᵻ", "ɪ")
    vowels = "ɑæʌɔɛəɚɝɜɪiʊuɒɐaeo"
    def stress(part):
        nuclei = re.findall(r"aɪ|aʊ|ɔɪ|oʊ|əʊ|eɪ|ɪə|eə|ʊə|[" + vowels + r"]|̩", part)
        if len(nuclei) <= 1:
            return re.sub("[ˈˌ]", "", part)
        # eSpeak marks the vowel nucleus. Put initial stress before the onset.
        part = re.sub(r"^([^" + vowels + r"ˈˌ]+)([ˈˌ])", r"\2\1", part)
        return re.sub(r"(tʃ|dʒ|s[ptk]r|[pbkfɡ]l|[pbtfdɡkθ]r|[pbkmfv]j|[skɡ]w|s[ptk]|[bdfɡhklmnprstvwzʃθðʒj])([ˈˌ])", r"\2\1", part)
    return "/" + " ".join(stress(w) for w in raw.strip(".,!?;: ").split()) + "/"


def guide(req):
    dll = phonemizer("en" if req["voice"].startswith("b") else "en-us")
    words = re.findall(r"[a-zA-Z]+(?:'[a-zA-Z]+)*", req["text"].replace("’", "'"))
    if not words:
        raise ValueError("请先输入英文。")
    return {"ipa": display_ipa(ipa_for(req["text"], dll)),
            "words": [{"word": w, "ipa": display_ipa(ipa_for(w, dll))} for w in words]}


def phonemes(text, accent):
    ipa = ipa_for(text, phonemizer(accent))
    for k, v in [("tʃ", "ʧ"), ("dʒ", "ʤ"), ("eɪ", "A"), ("aɪ", "I"),
                 ("aʊ", "W"), ("ɔɪ", "Y"), ("oʊ", "O"), ("əʊ", "Q"),
                 ("ɹ̩", "ɚ"), ("ɫ", "l"), ("g", "ɡ"), ("ʔ", "t")]:
        ipa = ipa.replace(k, v)
    return ipa


def pack_audio(x, rate):
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setparams((1, 2, rate, 0, "NONE", ""))
        w.writeframes(np.clip(x * 32000, -32767, 32767).astype("<i2").tobytes())
    return base64.b64encode(buf.getvalue()).decode()


def japanese(req):
    # Synchronous retrieval only, never open the default playback device here.
    import espeakng_loader as loader
    dll = C.CDLL(loader.get_library_path())
    dll.espeak_Initialize.argtypes = [C.c_int, C.c_int, C.c_char_p, C.c_int]
    rate = dll.espeak_Initialize(2, 0, str(Path(loader.get_data_path()).parent).encode(), 0x8000)
    if rate < 1 or dll.espeak_SetVoiceByName(b"ja") != 0:
        raise ValueError("日语语音不可用。")
    dll.espeak_SetParameter(1, int(145 * req.get("speed", 1)), 0)
    chunks = []
    @C.CFUNCTYPE(C.c_int, C.c_void_p, C.c_int, C.c_void_p)
    def receive(ptr, length, events):
        if ptr and length > 0:
            chunks.append(C.string_at(ptr, length * 2))
        return 0
    dll.espeak_SetSynthCallback(receive)
    text = req["text"][:260].encode("utf-8")
    dll.espeak_Synth.argtypes = [C.c_char_p, C.c_size_t, C.c_uint, C.c_int, C.c_uint, C.c_uint, C.c_void_p, C.c_void_p]
    if dll.espeak_Synth(text, len(text) + 1, 0, 1, 0, 1, None, None) or not chunks:
        raise ValueError("日语合成失败。")
    buf = io.BytesIO()
    with wave.open(buf, "wb") as w:
        w.setparams((1, 2, rate, 0, "NONE", ""))
        w.writeframes(b"".join(chunks))
    return {"audio": base64.b64encode(buf.getvalue()).decode()}


def speak(req):
    voice = req["voice"]
    if voice not in {"af_heart", "am_michael", "bf_emma"}:
        raise ValueError("请选择内置音色。")
    ipa = phonemes(req["text"], "en" if voice[0] == "b" else "en-us")
    vocab = json.loads((TTS / "tokens.json").read_text(encoding="utf-8"))["vocab"]
    ids = [vocab[ch] for ch in ipa if ch in vocab]
    if not 1 <= len(ids) <= 510:
        raise ValueError("请缩短跟读内容，并使用英文。")
    style = np.fromfile(TTS / (voice + ".bin"), dtype="<f4").reshape(-1, 256)
    model = engine(req.get("model") or TTS / "model_quantized.onnx")
    y = model.run(None, {"input_ids": np.array([[0, *ids, 0]], np.int64),
                         "style": style[len(ids):len(ids)+1],
                         "speed": np.array([req.get("speed", 1.)], np.float32)})[0].reshape(-1)
    return {"audio": pack_audio(y, 24000)}


IPA = dict(zip(
    "AA AE AH AO AW AY B CH D DH EH ER EY F G HH IH IY JH K L M N NG OW OY P R S SH T TH UH UW V W Y Z ZH TS DZ THH".split(),
    "ɑ æ ʌ ɔ aʊ aɪ b tʃ d ð ɛ ɝ eɪ f ɡ h ɪ iː dʒ k l m n ŋ oʊ ɔɪ p r s ʃ t θ ʊ uː v w j z ʒ ts dz θ".split()))


def symbol(phone):
    return "/" + {"AH0": "ə", "ER0": "ɚ"}.get(phone, IPA.get(phone.rstrip("012"), phone)) + "/"


def align(phones, words):
    # Compare the CTC phone stream to a dictionary pronunciation, keeping word boundaries.
    ref = [(phone, i) for i, (_, seq) in enumerate(words) for phone in seq]
    n, m = len(ref), len(phones)
    costs = np.zeros((n+1, m+1), dtype=np.int32)
    costs[:, 0] = np.arange(n+1)
    costs[0, :] = np.arange(m+1)
    for i, (phone, _) in enumerate(ref, 1):
        for j, heard in enumerate(phones, 1):
            costs[i, j] = min(costs[i-1, j]+1, costs[i, j-1]+1,
                              costs[i-1, j-1]+(phone.rstrip("012") != heard.rstrip("012")))
    misses = [[] for _ in words]
    i, j = n, m
    while i or j:
        different = i and j and ref[i-1][0].rstrip("012") != phones[j-1].rstrip("012")
        if i and j and costs[i, j] == costs[i-1, j-1]+different:
            if different:
                misses[ref[i-1][1]].append("目标 "+symbol(ref[i-1][0])+"，听到 "+symbol(phones[j-1]))
            i, j = i-1, j-1
        elif i and costs[i, j] == costs[i-1, j]+1:
            misses[ref[i-1][1]].append("未听清 "+symbol(ref[i-1][0]))
            i -= 1
        else:
            misses[ref[max(0, i-1)][1]].append("多听到 "+symbol(phones[j-1]))
            j -= 1
    return round(100*(1-int(costs[n, m])/max(n, m))), misses


def assess(req):
    text = req["text"].replace("’", "'").lower()
    tokens = re.findall("[a-z]+(?:'[a-z]+)*", text)
    lex = {}
    targets = set(tokens)
    for line in (PRON/"cmudict.dict").read_text(encoding="utf-8").splitlines():
        key, _, seq = line.partition(" ")
        if key in targets:
            lex[key] = seq.split("#")[0].split()
    unknown = sorted(targets-set(lex))
    if unknown or not tokens:
        raise ValueError("词典未收录这些词，请换一个表达："+"、".join(unknown[:5]))
    with wave.open(io.BytesIO(base64.b64decode(req["audio"])), "rb") as w:
        if w.getnchannels()!=1 or w.getsampwidth()!=2 or w.getframerate()!=16000:
            raise ValueError("请使用 16 kHz 单声道 16 位 WAV。")
        x = np.frombuffer(w.readframes(16000*31), dtype="<i2").astype(np.float32)/32768
    if len(x)<4800 or len(x)>480000 or np.std(x)<.001:
        raise ValueError("录音过短、太轻或过长，请靠近麦克风重读，控制在 30 秒内。")
    x = (x-x.mean())/(x.std()+1e-7)
    model = engine(req.get("model") or PRON/"model.int8.onnx")
    scores = model.run(None, {"audio": x[None, :]})[0][0]
    if scores.ndim!=2 or scores.shape[1]!=127:
        raise ValueError("检测模型必须使用 pronunciation-en 的 127 类音素词表。")
    vocab = {v:k for k,v in json.loads((PRON/"vocab.json").read_text()).items()}
    prev = -1
    heard = []
    for val in scores.argmax(axis=-1):
        label = vocab.get(int(val), "").replace("*", "")
        base = label.rstrip("012")
        if val!=prev and base.isalpha():
            heard.extend({"IR":["IH","R"],"AR":["AA","R"],"TR":["T","R"],"DR":["D","R"],"NK":["NG","K"]}.get(base,[label]))
        prev = val
    if not heard:
        raise ValueError("没有听清英文发音，请再读一次。")
    words = [(t, lex[t]) for t in tokens]
    score, misses = align(heard, words)
    details = [word+"  ·  "+(" / ".join(reversed(diff)) if diff else "匹配")
               for (word, _), diff in zip(words, misses)]
    return {"result": "音素匹配度  "+str(score)+"%\n"+"    \n".join(details),
            "score": score, "words": [{"word": w, "issue": "  ·  ".join(reversed(diff))}
                                        for (w, _), diff in zip(words, misses)]}


def probe(req):
    # Use only synthetic inputs. Never open the microphone or contact a service.
    speak(req)
    if req.get("remote"):
        return {"result": "本地朗读正常。跟读使用云端，未上传录音。"}
    if not (PRON / "cmudict.dict").stat().st_size or not json.loads((PRON / "vocab.json").read_text()):
        raise ValueError("发音词典不完整。")
    model = engine(req.get("detector") or PRON / "model.int8.onnx")
    output = model.run(None, {"audio": np.zeros((1, 16000), np.float32)})[0]
    if output.ndim != 3 or output.shape[-1] != 127:
        raise ValueError("发音检测模型输出格式不兼容。")
    return {"result": "朗读合成和发音检测均已通过。"}


def log_failure(req, err):
    """Keep diagnostics separate from stdout, which is the JSON protocol."""
    action = req.get("action") if isinstance(req, dict) else None
    if action not in ("speak", "guide", "assess", "probe"):
        action = "startup"
    try:
        detail = str(err).splitlines()[0][:600] if str(err) else ""
        if detail.startswith("词典未收录"):
            detail = "词典未收录部分单词"
        if isinstance(req, dict):
            for key, value in req.items():
                if key != "action" and isinstance(value, str) and value:
                    detail = detail.replace(value, "[redacted]")
        detail = re.sub(r"(?i)(?:[a-z]:[\\/]|\\\\|https?://).*", "[path]", detail)
        detail = re.sub(r"(?i)(?:bearer\s+|sk-|api[_-]?key\s*[:=]|token\s*[:=]).*", "[redacted]", detail)
        folder = Path(os.environ["LOCALAPPDATA"]) / "SproutStudy" / "logs"
        folder.mkdir(parents=True, exist_ok=True)
        handler = RotatingFileHandler(folder / "voice.log", maxBytes=262144, backupCount=2, encoding="utf-8")
        try:
            handler.setFormatter(logging.Formatter("%(asctime)s %(message)s"))
            handler.emit(logging.LogRecord("voice", logging.ERROR, "", 0, "%s %s: %s",
                                           (action, type(err).__name__, detail), None))
        finally:
            handler.close()
    except (OSError, KeyError, ValueError):
        print("Voice diagnostic unavailable:", type(err).__name__, file=sys.stderr)


if __name__ == "__main__":
    args = {}
    try:
        import numpy as np
        import onnxruntime as ort
        args = json.loads(sys.stdin.buffer.read().decode("utf-8-sig"))
        result = {"japanese": japanese, "speak": speak, "guide": guide, "assess": assess, "probe": probe}[args["action"]](args)
    except Exception as err:
        log_failure(args, err)
        if isinstance(err, (OSError, ImportError)):
            message = "本地语音文件不完整，请检查 Speech 目录和模型路径。"
        elif isinstance(err, ValueError):
            message = str(err)[:180]
        else:
            message = "模型载入或推理失败，请检查格式。"
        result = {"error": message + "（" + type(err).__name__ + "）"}
    print(json.dumps(result, ensure_ascii=True))
