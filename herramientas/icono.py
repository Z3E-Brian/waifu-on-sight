"""Dibuja src/WaifuOnSight/miras.ico: un visor con el punto de mira en ámbar (mismos colores que la app).

Uso: python3 herramientas/icono.py   (necesita Pillow)
"""
from pathlib import Path

from PIL import Image, ImageDraw

FONDO, TEXTO, ACENTO = (0x17, 0x1B, 0x21), (0xE6, 0xE8, 0xEB), (0xE8, 0xA3, 0x3D)


def icono(lado: int = 1024) -> Image.Image:
    s = lado / 64
    img = Image.new("RGBA", (lado, lado))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([1 * s, 1 * s, 63 * s, 63 * s], radius=9 * s, fill=FONDO)
    ancho = round(3.2 * s)
    for linea in ([10, 32, 23, 32], [41, 32, 54, 32], [32, 41, 32, 54]):
        d.line([v * s for v in linea], fill=TEXTO, width=ancho)
    d.ellipse([25 * s, 25 * s, 39 * s, 39 * s], outline=ACENTO, width=round(4 * s))
    return img


if __name__ == "__main__":
    destino = Path(__file__).resolve().parent.parent / "src/WaifuOnSight/miras.ico"
    icono().resize((256, 256), Image.LANCZOS).save(destino, sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (256, 256)])
    print(destino)
