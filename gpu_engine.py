"""Local Whisper Vulkan worker. No audio leaves the computer."""
import base64
import json
import queue
import subprocess
import threading

import numpy as np


class GpuEngine:
    def __init__(self, executable, model):
        self.lock = threading.Lock()
        self.messages = queue.Queue()
        self.process = subprocess.Popen(
            [str(executable), str(model)], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL, text=True, encoding="utf-8",
            creationflags=subprocess.CREATE_NO_WINDOW)
        threading.Thread(target=self._read, daemon=True).start()
        try:
            ready = self.messages.get(timeout=45)
            if not ready.get("ready"):
                raise RuntimeError(ready.get("error", "Moteur indisponible"))
            self.backend = ready.get("backend", "Vulkan")
        except Exception:
            self.close()
            raise

    def _read(self):
        try:
            for line in self.process.stdout:
                if line.startswith("@FAWZI@"):
                    self.messages.put(json.loads(line[7:]))
        finally:
            self.messages.put({"error": "Le moteur local s’est arrêté."})

    def transcribe(self, audio, language, start, end):
        data = np.asarray(audio, dtype="<f4").tobytes()
        request = json.dumps({"language": language or "auto",
                              "audio": base64.b64encode(data).decode("ascii")})
        with self.lock:
            self.process.stdin.write(request + "\n")
            self.process.stdin.flush()
            response = self.messages.get(timeout=35)
        if "error" in response:
            raise RuntimeError(response["error"])
        words, detected = [], None
        for segment in response.get("segments", []):
            detected = detected or segment.get("language")
            if segment.get("noSpeech", 0) > 0.75:
                continue
            for token in segment.get("tokens", []):
                text = token.get("text") or ""
                if text.startswith("[_"):
                    continue
                midpoint = (token["start"] + token["end"]) / 200.0
                if start <= midpoint < end:
                    words.append(text)
        return "".join(words).strip(), detected or language or "en"

    def close(self):
        if self.process.poll() is None:
            self.process.terminate()
        try:
            self.process.wait(timeout=5)
        except subprocess.TimeoutExpired:
            self.process.kill()
