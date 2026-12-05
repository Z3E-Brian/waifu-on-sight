# Waifu on Sight

Ventanita para Windows que muestra tus miras de tanque de War Thunder dibujadas en el visor, dónde cae cada una
respecto al punto de mira, y te deja agregar miras nuevas arrastrando el `.zip` o el `.blk` que bajaste.

## Usarla

1. Baja **`WaifuOnSight.exe`** de [Releases](../../releases/latest) y ábrelo. No se instala nada: usa .NET Framework
   4.8, que ya viene con Windows 10 y 11.
2. Si Windows dice «Windows protegió tu PC» (el programa no está firmado): **Más información → Ejecutar de todas
   formas**.
3. Arrastra a la ventana los `.zip`, `.blk` o carpetas de miras que bajaste (o usa **Agregar miras…**).

Qué hace con ellas:

- Cada mira va a `Documentos\My Games\WarThunder\Saves\<tu cuenta>\production\UserSights\all_tanks`, o a la
  carpeta de un tanque si el paquete la trae así. Los presets van a `tank_sight_presets`.
- No pisa nada: si ya tienes una mira distinta con el mismo nombre, la nueva queda como «nombre (2)».
- Las miras que quedaron donde el juego no las lee (sueltas en `UserSights` o una carpeta más adentro) aparecen en
  ámbar con el botón **Acomodar**.
- Clic en una mira: en grande, con dónde cae respecto al punto de mira. **Quitar** la manda a la papelera.

Si no encuentra tu carpeta (Documentos movido a otro disco, por ejemplo), elígela con **Cambiar carpeta**.

## Compilar

Necesita el SDK de .NET (cualquier versión reciente) en Windows:

```
dotnet run --project pruebas        # pruebas del núcleo y del dibujo
dotnet build src/WaifuOnSight -c Release -o publicar
```

Cada push compila y prueba en GitHub Actions; una etiqueta `v*` publica el `.exe` en Releases.
