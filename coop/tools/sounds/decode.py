# Turns the two downloads that aren't WAV into WAV, once: sound 4 is an MP3, sound 7 a zip with OGG files.
# Blender has a decoder for both in its audio module, so nothing has to be downloaded for it:
#   blender --background --factory-startup --python-exit-code 1 --python tools/sounds/decode.py -- <folder with the downloads> <folder for the WAV files>
# What it writes: one channel, 32-bit floating point, the rate that the file has.
import io, os, struct, sys, zipfile
import aud, numpy

sounds, into = sys.argv[sys.argv.index("--") + 1:]
os.makedirs(into, exist_ok=True)


def write(name, path):
    sound = aud.Sound.file(path)
    rate, channels = sound.specs
    data = numpy.asarray(sound.data(), dtype=numpy.float32).reshape(-1, int(channels))
    apart = float(numpy.abs(data - data.mean(axis=1, keepdims=True)).max()) if channels > 1 else 0.0
    one = data.mean(axis=1).astype("<f4").tobytes()
    head = struct.pack("<4sI4s4sIHHIIHH4sI", b"RIFF", 36 + len(one), b"WAVE", b"fmt ", 16, 3, 1, int(rate), int(rate) * 4, 4, 32, b"data", len(one))
    with open(os.path.join(into, name + ".wav"), "wb") as f:
        f.write(head + one)
    print("DECODED %s: %d Hz, %d channels (at most %.3f apart), %.2f s" % (name, rate, channels, apart, len(data) / rate))


write("04", os.path.join(sounds, "04-limb-torn-off", "rippingintomeat_0.mp3"))
with zipfile.ZipFile(os.path.join(sounds, "07-blood-lands", "25-CC0-mud-sfx.zip")) as z:
    for number, name in enumerate(sorted(n for n in z.namelist() if n.lower().endswith(".ogg")), 1):
        path = os.path.join(into, "one.ogg")
        with open(path, "wb") as f:      # aud reads files only. A name of ours, not the one in the zip
            f.write(z.read(name))
        write("07-%02d" % number, path)
    os.remove(path)
    print("DECODED also in the zip: " + ", ".join(n for n in z.namelist() if not n.lower().endswith(".ogg")))
