# Datos de ejemplo

Banco de datos completo para recorrer la aplicación con todos los roles y para ejecutar las 6 consultas
informacionales con resultados con sentido (#284). Cubre todo el modelo: catálogos, dietas, nutricionistas,
pacientes, banco de alimentos y platos, menús en todos sus estados, asignaciones, servicios, consumo,
valoraciones, revalorizaciones, usuarios y las fichas nutricionales de MongoDB.

| Archivo | Qué es |
|---|---|
| `datos-ejemplo.sql` | Datos de PostgreSQL, en una sola transacción. **Generado**: no se edita a mano. |
| `fichas-nutricionales.js` | Fichas nutricionales de MongoDB (mongosh). **Generado**: no se edita a mano. |
| `generar.py` | El generador. Es determinista (semilla fija): siempre produce los mismos datos y los mismos identificadores. |
| `test_generar.py` | Pruebas del generador. |
| `cargar.sh` | Carga los dos archivos en los contenedores de `docker compose`. |

> **Solo para entornos de demostración.** Todos los usuarios comparten la contraseña `Demo1234!`.

## Qué contiene

| Entidad | Cantidad | Detalle |
|---|---|---|
| Salas | 6 | Pediatría, Oncología, Geriatría, Medicina Interna A y B, Cirugía General |
| Nutricionistas | 10 | 3 jefes de nutrición; 1 recién incorporado, sin dietas autorizadas |
| Dietas | 8 | 2 pediátricas, 3 oncológicas, 3 geriátricas; una recién creada, sin menús ni pacientes |
| Pacientes | 48 | De 2 a 93 años; algunos inscritos en dos dietas y 4 recién ingresados, sin dieta |
| Alimentos | 69 | De los 5 grupos, los 4 tipos de preparación y los 3 niveles calóricos; 3 son condimentos que solo van dentro de platos |
| Platos | 27 | Cada uno con su composición (de 1 a 4 alimentos, con cantidad) |
| Menús | 64 | De abril a noviembre de 2026: 48 aprobados, 9 rechazados (cada uno con su menú de reemplazo) y 7 pendientes de revisión |
| Asignaciones | 204 | Solo de menús aprobados, a pacientes inscritos en la dieta del menú |
| Servicios | 405 | De 1 a 3 por asignación, siempre después de la aprobación |
| Consumos | 1628 | Por ítem servido, con su aceptación |
| Valoraciones | 205 | Con los cinco resultados; algunas asignaciones valoradas dos veces (seguimiento) |
| Revalorizaciones | 15 | 10 atendidas (con la valoración que generaron) y 5 pendientes |
| Usuarios | 59 | 1 administrador, los 10 nutricionistas y los 48 pacientes |
| Fichas (MongoDB) | 87 | Simples y compuestas; algunos ítems sin ficha, porque la ficha es opcional |

Además, el catálogo de **Excluye** gana una fila: la restricción *Sin lactosa* excluye el grupo *Lácteos*.

### Casos que se pueden ver a propósito

- **Menús rechazados con reemplazo:** todas las dietas con menús tienen al menos uno, salvo la de fácil
  masticación; la oncológica hiperproteica, la hiposódica y la hipoglucídica, dos. Cada rechazo tiene las
  observaciones del jefe y un menú de reemplazo aprobado de la misma dieta. Aparecen en la consulta 3.
- **Menús manuales que no cumplen sus parámetros:** el menú 3 declara 6 ítems y tiene 5; el 22 incluye una bebida que
  su distribución no prevé; el 51 incluye arroz blanco en una dieta con los cereales restringidos (y por eso se
  rechazó). La consulta 5 los marca.
- **Restricciones respetadas al elegir ítems:** la dieta sin gluten no tiene ítems con gluten; la sin lactosa, ninguno
  con leche; la hiposódica, ninguno con más de 300 mg de sodio; la hipoglucídica, ningún dulce.
- **Aceptación con patrón:** algunas verduras y legumbres (lentejas, berenjena, el pescado con vegetales…) se
  rechazan más. Se ve en las consultas 4 y 6b.
- **Correlación nivel calórico–resultado con signo distinto según la dieta:** positiva en la hiperproteica
  oncológica (≈ 0,85) y la normocalórica pediátrica (≈ 0,41), negativa en la hipoglucídica (≈ −0,87) y la hiposódica
  (≈ −0,61), y débil en las demás. La dieta de transición, sin menús, da NULL (consulta 6a).
- **Fichas variables:** unos alimentos tienen micronutrientes y otros no; en unos los alérgenos no están registrados
  (campo ausente) y en otros están registrados vacíos (`[]`). Los platos tienen ficha compuesta con modo de
  preparación y desglose por ingrediente, que coincide con su composición en PostgreSQL.

## Qué parámetros usar en cada reporte

En la aplicación, sección **Reportes**. Con `admin@menus.demo` se ven todas las dietas.

- **Reporte 1 (menús automáticos):** elegir *Normocalórica pediátrica* (11 menús), *Pediátrica sin gluten* (3) y
  *Blanda oncológica sin lactosa* (1). *Oncológica de transición* sale vacía.
- **Reporte 2 (alimentos más usados):** comparar *Normocalórica pediátrica* (encabezan arroz blanco y zanahoria, en 8
  menús) con *Geriátrica hiposódica* (papaya, en 8). Cambiar la cantidad recorta o amplía el ranking.
- **Reporte 3 (dictámenes de un revisor):** *Laura Méndez* (23 dictámenes, 1 rechazo), *Marisol Fuentes* (12, 2) y
  *Ernesto Valdés* (22, 6).
- **Reporte 4 (desempeño ante un menú):** dieta *Hipoglucídica geriátrica*, comparar el menú del 18/06/2026
  (se acepta el 54 %) con el del 24/07/2026 (96 %). El menú con más consumos es el del 24/07/2026 de
  *Geriátrica de fácil masticación*.
- **Reporte 5 (comparación entre dietas):** marcar las tres geriátricas para comparar repartos por grupo y nivel;
  marcar *Normocalórica pediátrica*, *Hiperproteica oncológica* e *Hipoglucídica geriátrica* para ver los menús que
  incumplen sus parámetros. «Solo menús finales» cambia los totales.
- **Reporte 6 (correlación nutricional):** sin fechas se ven los signos descritos arriba. Con **Desde** 01/04/2026 y
  **Hasta** 01/08/2026 la *Normocalórica pediátrica* da negativa (≈ −0,36); con **Desde** 01/08/2026 y **Hasta**
  30/11/2026, positiva (≈ 0,80). La *Blanda oncológica sin lactosa* y la *Pediátrica sin gluten* también cambian,
  pero con muy pocos menús en cada período. En los ítems más rechazados, con un mínimo de 10 consumos encabezan las
  lentejas (70 %).

## Cómo cargarlos

1. **Levantar los servicios** desde la raíz del repositorio, con el `.env` completo. `docker-compose.dev.yml` publica
   PostgreSQL en `127.0.0.1:5432` para el paso 2; sin él, la base solo es accesible dentro de Docker:

   ```bash
   docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
   ```

2. **Aplicar las migraciones** con el servicio `migrator` (la API no las aplica al arrancar; termina con código
   `0` y es idempotente):

   ```bash
   docker compose up migrator
   ```

3. **Cargar los datos:**

   ```bash
   scripts/datos-ejemplo/cargar.sh
   ```

   El script respeta `CONTENEDOR_POSTGRES` y `CONTENEDOR_MONGO` como IDs/nombres explícitos cuando
   `scripts/e2e/run.sh` los define (flujo E2E); sin ellos, resuelve exactamente un contenedor por servicio
   con `docker compose --env-file "$ENV_FILE" ps -q postgres|mongo` (flujo normal de Compose), por lo que
   funciona con cualquier `COMPOSE_PROJECT_NAME`; no asume nombres fijos de contenedor.

**Sin el script**, a mano:

```bash
ID_POSTGRES=$(docker compose ps -q postgres)
ID_MONGO=$(docker compose ps -q mongo)
docker exec -i "$ID_POSTGRES" psql -v ON_ERROR_STOP=1 -U <POSTGRES_USER> -d <POSTGRES_DB> < scripts/datos-ejemplo/datos-ejemplo.sql
docker cp scripts/datos-ejemplo/fichas-nutricionales.js "$ID_MONGO:/tmp/fichas-nutricionales.js"
docker exec "$ID_MONGO" mongosh --quiet "mongodb://<MONGO_USER>:<MONGO_PASSWORD>@localhost:27017/<MONGO_DB>?authSource=admin" --file /tmp/fichas-nutricionales.js
docker exec "$ID_MONGO" rm -f /tmp/fichas-nutricionales.js
```

### Volver a cargarlos

- El SQL no se carga dos veces: si los datos ya están, se detiene con un mensaje y no toca nada.
- Las fichas sí se pueden volver a cargar: reemplazan la de cada ítem, sin duplicar.
- Para empezar de cero, recree las bases. **Esto borra todos los datos de los volúmenes:**

  ```bash
  docker compose down -v
  ```

  (use el mismo `COMPOSE_PROJECT_NAME` con el que levantó el stack; los nombres de contenedor llevan ese prefijo)
  y repita los pasos 2 y 3.

## Usuarios

Contraseña de todos: **`Demo1234!`**

| Correo | Rol | Notas |
|---|---|---|
| `admin@menus.demo` | Admin | |
| `laura.mendez@menus.demo` | Nutricionista, **jefa** | Pediátricas y geriátricas |
| `ernesto.valdes@menus.demo` | Nutricionista, **jefe** | Oncológicas y geriátricas |
| `marisol.fuentes@menus.demo` | Nutricionista, **jefa** | Pediátricas y oncológicas |
| `javier.hernandez@menus.demo` | Nutricionista | Pediátricas |
| `ana.rojas@menus.demo` | Nutricionista | Pediátricas |
| `carlos.diaz@menus.demo` | Nutricionista | Oncológicas |
| `yanet.morales@menus.demo` | Nutricionista | Oncológicas, incluida la de transición |
| `raul.fernandez@menus.demo` | Nutricionista | Geriátricas |
| `daniela.suarez@menus.demo` | Nutricionista | Geriátricas |
| `pedro.ramirez@menus.demo` | Nutricionista | Sin dietas autorizadas |
| `gabriela.delgado@menus.demo` | Paciente | 15 años, Pediatría; con menús, consumos y valoraciones |
| `miguel.ortiz@menus.demo` | Paciente | 47 años, Oncología; pidió dos revalorizaciones |
| `lourdes.ramos@menus.demo` | Paciente | 85 años, Geriatría; inscrita en dos dietas |
| `isabel.ramirez@menus.demo` | Paciente | Recién ingresada, sin dieta |

El correo de cada paciente es `nombre.primerapellido@menus.demo`. La lista completa:

```sql
SELECT u.email, u.rol, coalesce(n.nombre, p.nombre) AS nombre
FROM usuarios u
LEFT JOIN nutricionistas n ON n.id = u.entidad_id
LEFT JOIN pacientes p ON p.id = u.entidad_id
ORDER BY u.rol, u.email;
```

## Identificadores

Los identificadores son fijos y legibles: el prefijo indica la entidad y el final, el número.

| Entidad | Forma | Ejemplo |
|---|---|---|
| Dieta | `d1e7a000-0000-4000-8000-00000000000N` | `…0003` = Hiperproteica oncológica |
| Menú | `3e700000-0000-4000-8000-0000000000NN` | `…0061` = el menú con más consumos |
| Nutricionista | `0a7e0000-0000-4000-8000-0000000000NN` | `…0002` = Ernesto Valdés (jefe) |
| Paciente | `9ac1e000-0000-4000-8000-0000000000NN` | |
| Ítem | `17e30000-0000-4000-8000-0000000000NN` | Alimentos del 1 al 69, platos del 70 al 96 |

Dietas: 1 Normocalórica pediátrica · 2 Pediátrica sin gluten · 3 Hiperproteica oncológica · 4 Blanda oncológica sin
lactosa · 5 Geriátrica hiposódica · 6 Hipoglucídica geriátrica · 7 Geriátrica de fácil masticación · 8 Oncológica de
transición.

## Las 6 consultas con estos datos

```sql
-- 1. Menús automáticos de la dieta hiperproteica, con creador y parámetros
SELECT * FROM consulta_1_menus_automaticos_por_dieta('d1e7a000-0000-4000-8000-000000000003');

-- 2. Los 10 alimentos más usados en los menús finales de la dieta pediátrica normocalórica
SELECT * FROM consulta_2_alimentos_mas_usados('d1e7a000-0000-4000-8000-000000000001', 10);

-- 3. Dictámenes del jefe Ernesto Valdés, con rechazos y sus menús de reemplazo
SELECT * FROM consulta_3_dictamenes_de_un_revisor('0a7e0000-0000-4000-8000-000000000002');

-- 4. Desempeño de los pacientes ante el menú con más consumos
SELECT * FROM consulta_4_desempeno_ante_un_menu('3e700000-0000-4000-8000-000000000061');

-- 5. Comparación de las tres dietas geriátricas
SELECT * FROM consulta_5_distribucion_por_grupo(ARRAY['d1e7a000-0000-4000-8000-000000000005',
    'd1e7a000-0000-4000-8000-000000000006', 'd1e7a000-0000-4000-8000-000000000007']::uuid[]);
SELECT * FROM consulta_5_distribucion_por_nivel(ARRAY['d1e7a000-0000-4000-8000-000000000005',
    'd1e7a000-0000-4000-8000-000000000006', 'd1e7a000-0000-4000-8000-000000000007']::uuid[]);
SELECT * FROM consulta_5_criterios_de_equilibrio(ARRAY(SELECT id FROM dietas));

-- 6. Nivel calórico y resultado nutricional
SELECT * FROM consulta_6a_correlacion_por_dieta();
SELECT * FROM consulta_6b_items_mas_rechazados(10, 5);
SELECT * FROM consulta_6c_revalorizados_frente_a_su_sala();
```

## Cómo cambiarlos

Se cambia `generar.py` y se vuelve a generar (Python 3.10 o superior, sin dependencias):

```bash
python3 scripts/datos-ejemplo/generar.py
```

Las pruebas del generador comprueban la composición de los platos, la variedad que necesitan los reportes y que los
archivos generados y las cantidades de este README estén al día:

```bash
python3 -m unittest discover -s scripts/datos-ejemplo
```

El generador comprueba las reglas de la base antes de escribir (por ejemplo: el revisor es jefe, está autorizado y no
creó el menú; un servicio no es anterior a la aprobación; una revalorización atendida evalúa la misma asignación).
Aun así, después de un cambio conviene cargarlo en una base limpia para confirmarlo.

Si cambia el esquema de la ficha en `src/Menus.Infrastructure/Mongo/FichaNutricionalEsquema.cs`, hay que actualizar
el validador que crea `fichas-nutricionales.js` (está en el generador).

La fecha de corte de los datos es el 23/11/2026: nada ocurre después.
