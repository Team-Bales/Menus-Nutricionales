# Informe Técnico de Software

Esta carpeta contiene el informe técnico de Menús Nutricionales (versión 1.0.0), redactado sobre la planilla oficial de la escuela.

## Archivos

- `plantilla-informe-tecnico.tex` — Fuente LaTeX del informe (clase `article`, A4, español con `babel`). Conserva el nombre de la plantilla de la que partió.
- `plantilla-informe-tecnico.pdf` — PDF compilado del informe (74 páginas).
- `PlanillaInformeTecnicoIS.pdf` — Planilla original en blanco, proporcionada por la escuela. No es el informe.
- `diagramas/` — Figuras que incluye el `.tex`: casos de uso, arquitectura y despliegue (fuente `.tex` y `.pdf` compilado) y las láminas del MERX (copias de las de `../MERX consolidado/`).

La copia para la entrega está en [`../Informe Técnico de Software.pdf`](../Informe%20T%C3%A9cnico%20de%20Software.pdf).

## Cómo compilar

Desde esta carpeta:

```bash
latexmk -pdf plantilla-informe-tecnico.tex
cp plantilla-informe-tecnico.pdf "../Informe Técnico de Software.pdf"
```

`latexmk` hace las pasadas que necesitan el índice y las referencias cruzadas. La copia no se actualiza sola: el segundo comando la sustituye por el PDF recién compilado.

Requisitos: TeX Live con `pdflatex` y los paquetes que declara el preámbulo del `.tex`. No requiere `lualatex` ni `xelatex`.

## Estructura del documento

- Portada e índice.
- Control de Versiones, sin numerar.
- 15 secciones numeradas: Resumen Ejecutivo; Alcance y Objetivos; Requisitos del Sistema; Contexto y Casos de Uso; Arquitectura del Sistema; Tecnologías y Dependencias; Estructura del Código Fuente; Configuración y Entorno; Modelo de Datos y Persistencia; API e Integraciones; Pruebas y Calidad; Rendimiento y Escalabilidad; Seguridad; Gestión de Riesgos; Limitaciones y Trabajo Futuro.
- 3 apéndices: A, Manual de Instalación para Evaluadores; B, Glosario de Términos Técnicos; C, Referencias Bibliográficas y Normativas.
