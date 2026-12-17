"""Arma pruebas/muestras/char.vromfs.bin: un char.vromfs.bin de juguete con el mismo formato que el del juego
(vromfs con zstd y XOR, tabla de nombres «nm» y .blk binarios «slim»), con cinco tanques de prueba.

Uso: python herramientas/vromfs_de_prueba.py   (necesita Python 3.14, que trae compression.zstd)
"""
import struct
from pathlib import Path
from compression import zstd

XOR = (0xAA55AA55, 0xF00FF00F, 0xAA55AA55, 0x12481248)

WPCOST = {   # id: (unitClass, country, rank)
    "us_ligero": ("exp_tank", "country_usa", 2),
    "us_mediano": ("exp_tank", "country_usa", 3),
    "de_pesado": ("exp_heavy_tank", "country_germany", 4),
    "de_caza": ("exp_tank_destroyer", "country_germany", 3),
    "su_aa": ("exp_SPAA", "country_ussr", 5),
    "avion": ("exp_fighter", "country_usa", 3),   # no es tanque: no debe salir
}
LIGEROS = {"us_ligero"}


def uleb(n: int) -> bytes:
    salida = bytearray()
    while True:
        b = n & 0x7F
        n >>= 7
        salida.append(b | (0x80 if n else 0))
        if not n:
            return bytes(salida)


class Nombres:
    def __init__(self):
        self.lista: list[str] = []

    def id(self, nombre: str) -> int:
        if nombre not in self.lista:
            self.lista.append(nombre)
        return self.lista.index(nombre)

    def archivo(self) -> bytes:
        crudo = b"".join(n.encode() + b"\0" for n in self.lista)
        return b"\0" * 40 + zstd.compress(uleb(len(self.lista)) + uleb(len(crudo)) + crudo)


def blk_slim(raiz: dict, nombres: Nombres) -> bytes:
    """Un dict anidado (valores str, int o bool) como .blk slim con zstd. Los bloques van a lo ancho, como en el
    juego: los hijos de cada bloque quedan seguidos."""
    bloques, cola = [], [("", raiz)]
    while cola:
        nombre, d = cola.pop(0)
        hijos = [(k, v) for k, v in d.items() if isinstance(v, dict)]
        bloques.append([nombre, d, hijos, 0])
        cola.extend(hijos)
    siguiente = 1
    for b in bloques:
        b[3] = siguiente
        siguiente += len(b[2])
    datos, params, cuerpo = bytearray(), bytearray(), bytearray()
    for nombre, d, hijos, primero in bloques:
        par = [(k, v) for k, v in d.items() if not isinstance(v, dict)]
        for k, v in par:
            if isinstance(v, bool):
                tipo, valor = 9, int(v)
            elif isinstance(v, int):
                tipo, valor = 2, v & 0xFFFFFFFF
            else:   # los textos, la mitad en la tabla compartida y la mitad en los datos del archivo
                tipo = 1
                if len(v) % 2:
                    valor = 0x80000000 | nombres.id(v)
                else:
                    valor = len(datos)
                    datos += v.encode() + b"\0"
            params += struct.pack("<II", nombres.id(k) | tipo << 24, valor)
        cuerpo += uleb(nombres.id(nombre) + 1 if nombre else 0) + uleb(len(par)) + uleb(len(hijos))
        if hijos:
            cuerpo += uleb(primero)
    n_param = len(params) // 8
    slim = uleb(0) + uleb(len(bloques)) + uleb(n_param) + uleb(len(datos)) + bytes(datos) + bytes(params) + bytes(cuerpo)
    return b"\x04" + zstd.compress(slim)


def vromfs(archivos: dict[str, bytes]) -> bytes:
    nombres = list(archivos)
    cab = 32
    pos_nombres = cab
    pos_textos = pos_nombres + 8 * len(nombres)
    textos = b"".join(n.encode() + b"\0" for n in nombres)
    pos_datos = (pos_textos + len(textos) + 15) // 16 * 16
    contenido = pos_datos + 16 * len(nombres)
    tabla, cuerpo, p = bytearray(), bytearray(), contenido
    for n in nombres:
        tabla += struct.pack("<IIII", p, len(archivos[n]), 0, 0)
        cuerpo += archivos[n]
        p += len(archivos[n])
    offsets, q = bytearray(), pos_textos
    for n in nombres:
        offsets += struct.pack("<Q", q)
        q += len(n.encode()) + 1
    plano = (struct.pack("<II", pos_nombres, len(nombres)) + b"\0" * 8 + struct.pack("<II", pos_datos, len(nombres))
             + b"\0" * 8 + bytes(offsets) + textos)
    plano = plano.ljust(pos_datos, b"\0") + bytes(tabla) + bytes(cuerpo)
    comprimido = bytearray(zstd.compress(plano))

    def mezclar(pos, claves):
        for i, k in enumerate(claves):
            struct.pack_into("<I", comprimido, pos + 4 * i, struct.unpack_from("<I", comprimido, pos + 4 * i)[0] ^ k)
    mezclar(0, XOR)
    mezclar((len(comprimido) & 0x03FFFFFC) - 16, XOR[::-1])
    return b"VRFs" + b"\0\0PC" + struct.pack("<II", len(plano), len(comprimido) | 0x40000000) + bytes(comprimido)


def main():
    nombres = Nombres()
    nombres.id("")   # el 0 no se usa como nombre de bloque
    wpcost = {u: {"unitClass": c, "country": p, "rank": r} for u, (c, p, r) in WPCOST.items()}
    etiquetas = {u: {"tags": {"type_light_tank": True, "type_tank": True}} for u in LIGEROS}
    etiquetas["us_mediano"] = {"tags": {"type_medium_tank": True, "type_tank": True}}
    archivos = {
        "config/wpcost.blk": blk_slim(wpcost, nombres),
        "config/unittags.blk": blk_slim(etiquetas, nombres),
    }
    archivos["nm"] = nombres.archivo()
    destino = Path(__file__).resolve().parent.parent / "pruebas" / "muestras" / "char.vromfs.bin"
    destino.write_bytes(vromfs(archivos))
    print(destino, destino.stat().st_size, "bytes")


if __name__ == "__main__":
    main()
