# Waifu on Sight

Ventanita para Windows que muestra tus miras de tanque de War Thunder dibujadas en el visor, dónde cae cada una
respecto al punto de mira, y te deja agregar miras nuevas arrastrando el `.zip` o el `.blk` que bajaste. Le pone
una mira a todos tus tanques de un tipo (ligeros, medianos, pesados, cazatanques, antiaéreos) de un clic. También
instala mods de voces (tripulación, radio) arrastrando su `.zip`.

## Usarla

1. Baja **`WaifuOnSight.exe`** de [Releases](../../releases/latest) y ábrelo. No se instala nada: usa .NET Framework
   4.8, que ya viene con Windows 10 y 11.
2. Si Windows dice «Windows protegió tu PC» (el programa no está firmado): **Más información → Ejecutar de todas
   formas**.
3. Arrastra a la ventana los `.zip`, `.blk` o carpetas de miras o de voces que bajaste (o usa **Agregar…**).

Qué hace con ellas:

- Cada mira va a `Documentos\My Games\WarThunder\Saves\<tu cuenta>\production\UserSights\all_tanks`, o a la
  carpeta de un tanque si el paquete la trae así. Los presets van a `tank_sight_presets`.
- No pisa nada: si ya tienes una mira distinta con el mismo nombre, la nueva queda como «nombre (2)».
- Las miras que quedaron donde el juego no las lee (sueltas en `UserSights` o una carpeta más adentro) aparecen en
  ámbar con el botón **Acomodar**.
- Clic en una mira: en grande, con dónde cae respecto al punto de mira. **Quitar** la manda a la papelera.

Si no encuentra tu carpeta (Documentos movido a otro disco, por ejemplo), elígela con **Cambiar carpeta**.

### Miras por tipo de tanque

El juego solo deja elegir la mira por tanque o por nación y rango. Aquí, en el detalle de una mira de `all_tanks`,
**Ponerla en tus tanques** tiene un botón por tipo (con cuántos tanques tuyos hay de cada uno) y uno para todos:

- El tipo de cada tanque lo saca de los archivos del juego (`char.vromfs.bin`: `wpcost.blk` y, para separar ligeros
  de medianos, `unittags.blk`), así que sirve también para los tanques que salgan después.
- Escribe la mira de cada tanque en la configuración de tu cuenta (`production\global.blk`, `tankSightSettings`). Si
  un tanque no tenía entrada propia, copia la de su nación y rango (mismos colores y ajustes) y solo cambia la mira.
- Solo cuentan los tanques que ya usaste (los que el juego anotó en tu configuración); uno nuevo toma la mira cuando
  vuelvas a ponerla.
- Con War Thunder abierto no hace nada: al cerrarse el juego guarda su configuración y borraría el cambio.
- Antes de cambiar `global.blk` guarda una copia en `%APPDATA%\WaifuOnSight\respaldos` (las 15 últimas).
- En la lista, cada mira dice en verde en qué tipos está puesta.

### Voces

Un `.zip` que trae sonidos (archivos `.bank`, como los mods de voces de tripulación de WT Live) va a la carpeta del
juego, no a la de miras:

- Los archivos se copian a `War Thunder\sound\mod` (los originales del juego no se tocan).
- Prende los mods de sonido en `config.blk` (`enable_mod:b=yes` dentro de `sound{}`); guarda una copia del
  `config.blk` de antes en `%APPDATA%\WaifuOnSight`.
- Busca el juego en las bibliotecas de Steam y donde lo instala el launcher de Gaijin; si no lo encuentra, te
  pide la carpeta (la que tiene `config.blk`).
- Con War Thunder abierto no hace nada: ciérralo primero.
- **Quitar voces** manda los archivos de `sound\mod` a la papelera y vuelven las voces normales.

## Compilar

Necesita el SDK de .NET (cualquier versión reciente) en Windows:

```
dotnet run --project pruebas        # pruebas del núcleo y del dibujo
dotnet build src/WaifuOnSight -c Release -o publicar
```

Cada push compila y prueba en GitHub Actions; una etiqueta `v*` publica el `.exe` en Releases. Las librerías (zstd,
para leer los archivos del juego) van dentro del `.exe` con Costura.

`pruebas/muestras/char.vromfs.bin` es un juego de juguete con el mismo formato que el real; se arma con
`python herramientas/vromfs_de_prueba.py` (Python 3.14).
