# ADR-017: Reportes con gráficos SVG y exportación a PDF desde el navegador

**Estado:** Aceptado
**Fecha:** 2026-11-29 (#91)

## Contexto

El #90 dejó los seis endpoints de reportes con sus filtros y su ordenamiento por columna. El #91 pide las páginas
Blazor que los muestran «en tablas y gráficos», con «la posibilidad de exportar la información mostrada a ficheros
con formato PDF» (enunciado, líneas 65–67 y 83). El cliente es Blazor WebAssembly y hasta ahora no tenía ni gráficos
ni exportación: solo tablas y formularios.

Había que decidir cómo dibujar los gráficos y cómo generar el PDF sin inflar el proyecto con dependencias nuevas ni
duplicar la lógica de los reportes.

## Decisiones

1. **Los gráficos son componentes SVG propios** (`GraficoDeBarras`, `GraficoTorta`), sin Chart.js ni interop de
   JavaScript. Se dibujan con los datos que ya devolvió la API, se prueban con bUnit y se imprimen junto con la
   tabla. Las barras son horizontales (etiquetas largas legibles) y la torta es un anillo con leyenda y porcentajes.
   - *Por qué:* barras y tortas cubren las seis consultas; el radar de la consulta 5 se sustituye por barras por
     dieta, que comunican lo mismo sin una librería de 200 KB ni un canvas imposible de probar.
   - *Límite aceptado:* sin tooltips ni animaciones; el detalle exacto está en la tabla y en el `<title>` de cada
     barra.

2. **El PDF se genera con la impresión del navegador.** El botón «Exportar PDF» llama a `window.print()` y una hoja
   de estilos `@media print` oculta el menú, la barra superior y los filtros, y muestra una cabecera con el título
   del reporte y la fecha de generación. El usuario elige «Guardar como PDF» en el diálogo.
   - *Por qué:* cumple «exportar la información mostrada a ficheros con formato PDF» sin endpoint nuevo, sin
     QuestPDF ni jsPDF/html2canvas, y sin duplicar las consultas en el servidor. Es la opción más simple para un
     proyecto universitario y la que menos superficie de error agrega.
   - *Límite aceptado:* el archivo lo produce el navegador, así que el nombre y los márgenes los elige el usuario, y
     no hay un PDF descargable por enlace directo.

3. **El ordenamiento lo sigue aplicando la API.** La UI solo guarda la columna y la dirección (`OrdenDeReporte`) y
   las envía en cada consulta; no reordena en memoria. Así el orden es el mismo que el de los endpoints y funciona
   con los reportes paginados o limitados por `top`. La columna `nivelCalorico` (C2, C4 y C5) sigue el orden del
   nomenclador —Bajo, Medio, Alto— y no el alfabético (#472). Lo único que la página calcula con las filas recibidas
   es la tasa de aceptación de C4 agregada por nivel calórico y del menú completo (Σ aceptaciones ÷ Σ servicios,
   consulta 4), que no reordena la tabla.

4. **Los reportes quedan para Nutricionista y Admin**, como la política `NutricionistaOAdmin` de la API. «Todos los
   tipos de usuario» se interpreta como todos los que pueden consultar reportes: el botón de PDF está en las seis
   páginas. Para que el Admin pueda elegir el menú del reporte de desempeño, `GET /api/menus` pasa a
   `NutricionistaOAdmin`; el detalle y las acciones del menú siguen siendo del nutricionista. Desde el #410 (RF-07)
   un nutricionista solo elige entre las dietas que atiende, y desde el #476 la API lo impone también: C1
   (`menus-automaticos`), C2 (`alimentos-mas-usados`), C4 (`desempeno-menu`) y C5 (`comparacion-dietas`)
   responden 404 si la dieta o el menú no existe y 403 si el nutricionista no está autorizado para la dieta; las
   páginas de reportes solo ofrecen las dietas autorizadas, para no forzar un 403 evitable. Las consultas por
   paciente (`menus`, `valoraciones`, `consumos`) filtran al nutricionista a sus dietas autorizadas (lista vacía si
   ninguna, nunca 403).
   - *Pendiente:* el paciente no entra en estos seis reportes. La exportación a PDF de su propia información (sus
     valoraciones por dieta) queda para el #411.

## Alternativas consideradas

| Alternativa | Razón de descarte |
|---|---|
| Chart.js por interop de JavaScript | Más vistoso, pero exige un bundle, complica las pruebas y no aporta a las seis consultas |
| Gráficos dibujados en el servidor (imágenes) | Un endpoint por gráfico y otra vez los mismos datos; el SVG del cliente ya se imprime |
| PDF en el servidor con QuestPDF | PDF descargable y testeable, pero agrega dependencia, licencia y un endpoint por reporte para un requisito que el navegador ya cubre |
| jsPDF + html2canvas en el cliente | PDF real sin tocar la API, pero pesado y frágil con SVG y tablas anchas |
| Reordenar en memoria en la página | Rompe el orden de los reportes con `top` o paginación y duplica la lógica del API |

## Consecuencias

- ✅ Cero dependencias nuevas: los gráficos son Razor + SVG y el PDF es la impresión del navegador.
- ✅ Los componentes de gráficos y la cabecera ordenable se prueban con bUnit como cualquier otro componente.
- ✅ El orden de las tablas es exactamente el de la API, columna por columna.
- ⚠️ El PDF depende del diálogo del navegador y de la hoja de impresión; si se agrega una página nueva, tiene que
  marcar como `no-print` lo que no deba salir y usar `EncabezadoDeImpresion`.
- ⚠️ `GET /api/menus` cambió de política para el Admin; está anotado en la matriz RBAC y en las pruebas de
  autorización.
