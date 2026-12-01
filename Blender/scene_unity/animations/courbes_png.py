"""Trace toutes les courbes de profils.py dans un PNG (contrôle visuel), sans dépendance.
python courbes_png.py <sortie.png>
"""
import os, struct, sys, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import profils


def tracer(chemin, larg=1200, haut_case=150, cols=4):
    courbes = [(f + "/" + n, us, sons) for f, v in profils.tout().items() for n, (us, sons) in v.items()]
    W, Hc = larg // cols, haut_case
    H = Hc * ((len(courbes) + cols - 1) // cols)
    img = [bytearray(b"\x12\x12\x16" * larg) for _ in range(H)]

    def px(x, y, c):
        if 0 <= x < larg and 0 <= y < H:
            img[y][3 * x:3 * x + 3] = bytes(c)

    for k, (nom, us, sons) in enumerate(courbes):
        ox, oy = (k % cols) * W, (k // cols) * Hc
        Y = lambda u: oy + Hc - 12 - int(max(-0.05, min(1.1, u)) * (Hc - 30))
        X = lambda i: ox + 6 + int(i / max(1, len(us) - 1) * (W - 12))
        for u in (0.0, 1.0):
            for x in range(ox + 6, ox + W - 6):
                px(x, Y(u), (60, 60, 72))
        for nomson, t in sons:              # instants des sons : traits verticaux
            c = {"choc": (200, 70, 60), "loquet": (90, 160, 220), "grincement": (150, 150, 150)}[nomson]
            for y in range(oy + 8, oy + Hc - 8):
                px(X(int(t * profils.FPS)), y, c)
        prev = None
        for i, u in enumerate(us):
            p = (X(i), Y(u))
            if prev:
                for t in range(11):
                    px(int(prev[0] + (p[0] - prev[0]) * t / 10), int(prev[1] + (p[1] - prev[1]) * t / 10), (235, 195, 90))
            prev = p
    raw = b"".join(b"\x00" + bytes(r) for r in img)

    def bloc(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    with open(chemin, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + bloc(b"IHDR", struct.pack(">IIBBBBB", larg, H, 8, 2, 0, 0, 0))
                + bloc(b"IDAT", zlib.compress(raw, 6)) + bloc(b"IEND", b""))
    return [n for n, _, _ in courbes]


if __name__ == "__main__":
    print(tracer(sys.argv[1]))
