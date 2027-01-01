# Nuestro libro de cuentas

App de escritorio para Mac (C# + Avalonia + SQLite) para llevar un libro de cuentas con **varios bancos**:
cada banco tiene su libro con **Debe · Haber · Total**, y hay un **Total general** que los suma.
Los datos son locales: viven en el propio Mac, no hay servidor ni cuentas.

*Es una app independiente de la web `NuestroDineroWeb` (Next.js) que hay en la raíz de este repositorio.*

## Qué hace
- **Bancos**: los que quieras (3 es lo habitual), con nombre, tipo de cuenta, color y saldo inicial. Se pueden editar y archivar.
- **Libro**: Fecha · Concepto · Debe (sale) · Haber (entra) · Total (saldo acumulado), por mes.
- **Apuntes**: crear, editar y borrar; con categoría.
- **Traspasos** entre bancos: dos apuntes enlazados que no cuentan como gasto ni ingreso, y se borran juntos.
- **Filtros**: mes, búsqueda (sin distinguir tildes), tipo (gastos/ingresos/traspasos), categoría y orden.
- **Resumen del mes** y **gastos por categoría**.
- **Copias de seguridad**: automática semanal, automática antes de actualizar, manual a donde quieras, y recuperar.
- **Exportar a Excel (.xlsx)**: una pestaña «Todos» y una por banco, con el mismo formato del Libro de cuentas (se puede volver a importar).

## Estructura
```
src/LibroDeCuentas.Core      Lógica y datos (sin interfaz): dinero, saldos, SQLite, migraciones, copias
src/LibroDeCuentas.Desktop   La app (Avalonia 11 + CommunityToolkit.Mvvm)
tests/LibroDeCuentas.Tests   Tests de Core (dinero, migraciones, copias, saldos, base de datos)
tests/LibroDeCuentas.UiTests Tests de la app sin ventana real (flujos) + capturas de pantalla
build/                       Empaquetado para Mac (.app + .zip + instalador)
assets/                      Icono (SVG, PNG 1024 y .icns)
```

## Probar y ejecutar
Hace falta el SDK de .NET 8.

```bash
dotnet test LibroDeCuentas.sln                 # todos los tests
dotnet run --project src/LibroDeCuentas.Desktop   # abrir la app
LIBRO_DATA_DIR=/tmp/prueba dotnet run --project src/LibroDeCuentas.Desktop   # con datos de prueba aparte
LIBRO_SHOTS_DIR=./screenshots dotnet test tests/LibroDeCuentas.UiTests       # genera capturas de pantalla
```

## Crear la app para Mac
```bash
build/package-mac.sh              # Mac con chip Apple (M1, M2, M3…)
build/package-mac.sh osx-x64      # Mac con chip Intel
```
Genera `dist/NuestroLibroDeCuentas-<versión>-<chip>.zip` con `LibroDeCuentas.app`, `Instalar.command` y `LEEME.txt`.
La app no está notarizada por Apple (eso cuesta 99 $/año), así que `Instalar.command` quita la marca de
«descargado» y la firma en local. Los pasos para quien la reciba están en `build/LEEME.txt`.
El flujo `.github/workflows/libro-de-cuentas.yml` hace lo mismo en un Mac de GitHub y deja el `.zip` como artefacto.

## Importar desde el Excel «Libro de cuentas»

Ajustes → **Importar desde Excel…**. El **Excel manda**: al importar, en cada banco que venga en el Excel se
sustituyen **todos** sus apuntes y su saldo inicial por lo que diga el Excel (no hay duplicados y las
correcciones hechas en el Excel se reflejan). Los bancos que no están en el Excel no se tocan.

- Cada pestaña con las columnas `Fecha · Concepto · Debe · Haber · Saldo` (fila 4) es un banco. El nombre sale de la
  celda B1 y el saldo inicial de E5. Se saltan `Resumen`, `Gastos` y las hojas de hipoteca.
- Los traspasos (`Traspaso a…` en el Debe y `Traspaso desde…` en el Haber, misma fecha e importe) se emparejan y
  se guardan como traspasos enlazados. Los que no tienen pareja se importan como apuntes normales, con aviso.
- Recargas de tarjeta: se apuntan UNA vez, en el Debe del banco («Traspaso a Prepago M»). Si la hoja de la tarjeta tiene en D1
  «Recargas desde BBVA:», la app crea el Haber correspondiente en la tarjeta y enlaza los dos apuntes como traspaso.
- La categoría se adivina por el concepto (`CategoryGuesser`); se puede corregir a mano en la app.
- Antes de aplicar se muestra un resumen y se guarda una copia de seguridad (`antes-de-importar-…` en «Copias»).
- Se comprueba que el saldo resultante coincide con el «saldo actual» calculado por el Excel; si no, avisa.
- No necesita librerías: `XlsxReader` lee el `.xlsx` (un zip con XML) directamente.

## Dónde se guardan los datos
`~/Library/Application Support/LibroDeCuentas/` → `libro.db` y la carpeta `Copias/`.
**Siempre fuera de la app**, así que sustituir o actualizar la app nunca toca los datos.
(Con `LIBRO_DATA_DIR` se puede apuntar a otra carpeta.)

## Cómo se actualiza la base de datos sin perder datos
- El número de versión del esquema vive en el propio archivo (`PRAGMA user_version`).
- Al arrancar, `Migrator` aplica los pasos que falten. **Antes de tocar nada hace una copia** (`Copias/antes-de-actualizar-…`).
- Cada paso va en su propia transacción: o se aplica entero o no se aplica.
- Si el archivo es de una versión **más nueva** que la app, **no se abre** (para no estropearlo) y se avisa.
- Se conservan las últimas 5 copias de actualización, 8 semanales y 3 de restauración.

### Añadir un cambio en la base de datos
1. Añade una `Migration` nueva al final de `Migrations.All` (`src/LibroDeCuentas.Core/Data/Migrations.cs`) con el número siguiente.
2. **Nunca edites una migración ya publicada.** Los cambios destructivos (borrar o renombrar columnas) se hacen en dos versiones.
3. Añade un test en `MigratorTests`/`BackupTests` con datos de la versión anterior.

## Decisiones de diseño
- **Dinero en céntimos** (`long`), nunca `double`. Formato y lectura al estilo español sin depender de la cultura del sistema.
- **El Total no se guarda**: se calcula siempre a partir de los apuntes, así no puede descuadrarse.
- **Debe = sale dinero, Haber = entra dinero** (convención intuitiva de libro personal, no la contable estricta).
- **Sin ORM**: `Microsoft.Data.Sqlite` directo + migraciones propias. Es poco código, fácil de auditar y sin magia al actualizar.
- Los bancos con apuntes **se archivan**, no se borran: dejan de verse y de sumar, pero los datos siguen en el archivo.
