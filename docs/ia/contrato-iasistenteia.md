# Contrato de la integración de IA: `IAsistenteIA`

**Estado:** Aceptado con el ADR-015 (actualización del 2026-11-28). Desarrolla el ADR-015 y amplía su alcance (ver §1).
**Entrega:** la IA entra en v1.0 (informe final: 17-12-2026).

Este documento fija **la interfaz, los datos y la regla de privacidad**, no la implementación. Quien tome una
subtarea de IA debe poder trabajar solo con esto y con el ADR-015.

> Nombre: el puerto se llama `IAsistenteIA`, como en el ADR-015 y en los issues #297 y #299.

## 1. Objetivo y casos de uso

La IA ofrece **explicaciones confiables** de análisis sobre **todos los datos del sistema** y sirve a tres usos:

| Tarea (`TareaIA`) | Para qué | Quién |
|---|---|---|
| `ExplicarAnalisis` | Explicar en lenguaje natural un análisis (una valoración, un reporte, un consumo) | Nutricionista; el paciente solo su propia valoración, por el camino determinista |
| `SugerirAcciones` | Borradores de recomendación para el nutricionista | Nutricionista |
| `GuionParaPaciente` | Guion para que un nutricionista novato explique el caso a un paciente sin formación médica | Nutricionista |

**Principio de diseño:** *todos* los datos deben poder llegar a la IA, pero **no hace falta enviarlos todos**. Una
petición puede llevar toda la información de un paciente y de sus menús relacionados, o mucho menos: un solo bloque
pequeño basta. Cada fuente de datos es un **bloque de contexto** independiente, que se suma por petición (§4). Incorporar una fuente nueva
(p. ej. la ficha nutricional, #283, que se incorpora más adelante) es añadir un proveedor de contexto; el puerto no cambia.

Lo que no cambia del ADR-015: la IA **verbaliza y sugiere sobre datos ya calculados**. No calcula, no modifica la
valoración, no escribe en la base y no genera SQL. El paciente masivo no genera llamadas al LLM.

## 2. Qué datos existen hoy

- `ValoracionNutricional`: **resultado de catálogo** (1 a 5) fijado por el nutricionista sobre un menú y un paciente.
- `Consumo`: **aceptó o rechazó** un ítem del menú en un servicio.
- Niveles calóricos de los ítems, dietas, menús, alérgenos.
- Las seis consultas informacionales (reportes de #90).
- Ficha nutricional (macro y micronutrientes): MongoDB, alta y consulta en #283, **más adelante**.

No hay hoy cifras de cobertura por nutriente; los bloques que las necesiten llegarán con #283.

## 3. Arquitectura: la privacidad se aplica al construir el prompt

```text
datos reales ─► proveedores de contexto ─► ConstructorDePrompt ─► AuditorDePrompt ─► IAsistenteIA ─► texto
 (BD, Mongo)     (transforman: §5)          (único que arma        (red de seguridad,   (solo        │
                                             el texto)             §5.4)                transporte)  ▼
                                                                                      VerificadorDeCifras ─► RespuestaIADto
```

- **Todo lo que decide qué ve el modelo es código determinista del servidor**, probado con pruebas unitarias. El
  modelo nunca recibe un dato personal, ni siquiera «para que lo ignore».
- **El puerto es solo transporte.** No sabe de bloques, roles, caché ni privacidad:

```csharp
public interface IAsistenteIA
{
    /// <exception cref="AsistenteIANoDisponibleException">
    /// Proveedor caído, timeout, respuesta vacía o IA deshabilitada.
    /// </exception>
    Task<string> CompletarAsync(PromptIA prompt, CancellationToken ct = default);
}

/// Texto final listo para enviar. Solo lo crea ConstructorDePrompt (constructor `internal`).
public sealed record PromptIA(string Sistema, string Usuario);
```

- **`PromptIA` solo lo puede crear el `ConstructorDePrompt`** (constructor interno) y este solo acepta
  `BloqueDeContexto` ya transformados. Una entidad, un `Guid` o un DTO crudo **no compilan** como entrada.
- **La garantía no depende del proveedor.** Aunque alguien configure un proveedor externo (OpenAI, NVIDIA NIM) con
  su API key, lo que sale del servidor ya está transformado. La `ApiKey` va solo en la cabecera HTTP del adaptador:
  **nunca en el prompt, ni en los logs**.
- **No se registra el prompt ni la respuesta** (ni en logs ni en la caché de la base); solo la tarea, los bloques
  usados, la latencia y el resultado.

Lo que orquesta el servicio `ExplicadorIA` (#330, en `Menus.Application/IA/Orquestacion/`). Lo llaman `ConsultarIAQuery` (§11.1) y `ObtenerExplicacionQuery` (§11.2). Sus piezas son interfaces de ese mismo espacio de nombres, con versiones provisionales en `Orquestacion/Provisionales/` que cada issue reemplaza sin tocar el orquestador: `IConstructorDePrompt` y `IAuditorDePrompt` (#326), `IGeneradorDeterminista` (#328). La caché (`ICacheDeRespuestasIA`, #329) ya es la definitiva, `CacheDeRespuestasIA`. El modelo responde un JSON con la forma de `RespuestaIADto`; si no lo hace, su texto va a `Resumen` con una advertencia.

```csharp
public enum TareaIA { ExplicarAnalisis, SugerirAcciones, GuionParaPaciente }

public sealed record RespuestaIADto(
    string Resumen,
    IReadOnlyList<SeccionDto> Secciones,        // en GuionParaPaciente: los pasos del guion, en lenguaje llano
    IReadOnlyList<string> Recomendaciones,
    IReadOnlyList<string> Advertencias,
    IReadOnlyList<string> FuentesUsadas,
    bool GeneradoPorIA);

public sealed record SeccionDto(string Titulo, string Texto);
```

Las listas nunca son `null`. `GeneradoPorIA` es `true` solo si el texto salió del LLM.

## 4. Contexto por bloques

```csharp
public sealed record BloqueDeContexto(
    string Fuente,                                  // «valoracion», «aceptacion», «reporte-4», «ficha»…
    int Version,                                    // versión del esquema del bloque
    string Resumen,                                 // forma compacta en texto, la que va al prompt
    IReadOnlyDictionary<string, double> Cifras);    // las cifras que contiene, para verificar (§6)

public sealed record ResultadoDeContexto(
    BloqueDeContexto? Bloque,                       // null si no hay datos para esta fuente
    IReadOnlyList<string> Advertencias);            // advertencias de construcción (p. ej., generalización por privacidad)

public interface IProveedorDeContexto
{
    string Fuente { get; }
    Task<ResultadoDeContexto?> ConstruirAsync(ContextoDeCaso caso, CancellationToken ct = default);
}
```

- **Un proveedor por fuente**, registrado por reflexión como los manejadores (ADR-010): sumar una fuente no toca
  el puerto ni el constructor del prompt.
- `ContextoDeCaso` identifica el caso en el servidor (valoración, paciente, menú, dieta). **Nunca sale de
  Application**: el proveedor lo usa para leer y devuelve solo el bloque ya transformado.
- **Cada proveedor aplica las reglas de §5 a su fuente.** Las transformaciones comunes (edad → categoría, código
  opaco, fechas relativas) viven en un único `TransformadorDePaciente` que todos reutilizan, para que la regla sea una sola.
- **`ResultadoDeContexto` es el envoltorio que devuelve el proveedor.** Contiene el `BloqueDeContexto` (o `null` si no hay datos)
  y las `Advertencias` generadas durante la construcción (p. ej., por generalización de datos poco frecuentes).
  **Las advertencias no forman parte de `Resumen` ni llegan al modelo**: son metadatos para el orquestador y la UI.
- **`BloqueDeContexto` conserva exactamente cuatro campos:** `Fuente`, `Version`, `Resumen`, `Cifras`.
  Rechaza fuente vacía, versión < 1 y cifras NaN/Infinity. Copia defensivamente `Cifras`.
  Su `ToString` no expone `Resumen` ni `Cifras`.

Fuentes previstas:

| Fuente | Contenido | Disponible |
|---|---|---|
| `valoracion` | Resultado (nombre y valor 1 a 5), dieta | Ya (#325) |
| `aceptacion` | Tasa de aceptación global y por nivel calórico; ítems más rechazados (máx. 5) | Ya (#325) |
| `reporte-1` … `reporte-6` | Resumen de cada consulta informacional (#90), con los parámetros tomados del caso: la dieta del menú valorado, su revisor o el propio menú | Ya (#335) |
| `ficha` | Macro y micronutrientes, alérgenos, técnica y tiempo de preparación de cada ítem del menú valorado | Ya (#336) |
| `menu` / `dieta` | Composición del menú valorado (distribución declarada y real, niveles, grupos, ítems) / definición de su dieta (grupos requeridos y prohibidos, restricciones, ítems compatibles por nivel) | Ya (#382) |

### Qué bloques entran en cada petición

La cantidad de información es **libre**: desde un único bloque hasta todos los disponibles del caso. Enviar menos
reduce coste, latencia y ruido; enviar más da más contexto. No hay una cantidad obligatoria.

1. El **nutricionista elige** los bloques en la pestaña de IA, cualquiera de los disponibles (por defecto, los de la
   tabla siguiente).
2. Un tope técnico, para no pasar el límite del modelo: `IA:MaxBloques` y `IA:MaxCaracteresDeContexto`. Si se pasa,
   se descartan los de menor prioridad y se avisa en `Advertencias` de la respuesta final. Se pueden subir según el modelo que se use.
3. Fase 2: un clasificador de intención sugiere los bloques a partir de la pregunta (ADR-015 §6).

| Tarea | Bloques por defecto |
|---|---|
| `ExplicarAnalisis` | `valoracion`, `aceptacion` |
| `SugerirAcciones` | `valoracion`, `aceptacion`, `ficha` (si existe) |
| `GuionParaPaciente` | `valoracion`, `aceptacion` |

La `Pregunta` libre del nutricionista (opcional, solo en `ExplicarAnalisis` y `SugerirAcciones`) pasa por el mismo
`AuditorDePrompt` y **no se cachea**.

## 5. Privacidad

**Regla (decisión del equipo):** *todos* los datos clínicos entran en el prompt; **ningún dato personal**. Es
determinista y se aplica **al construir el prompt**, por código, nunca por instrucción al modelo.

### 5.1 Qué se transforma

| Dato | Tratamiento |
|---|---|
| Nombre, `Guid` de paciente, menú o nutricionista | **Se elimina.** El texto dice «el paciente»; si hay varios en un mismo bloque, un código opaco por petición (`P1`, `P2`) |
| Edad | **Categoría** de rango: 0-12, 13-17, 18-39, 40-64, 65+ |
| Sala de hospitalización | **Se elimina** (identifica por ubicación) |
| Fechas exactas | **Relativas** («hace 3 días», «semana 2 del menú») |
| Dietas, alérgenos, valoración, aceptación y rechazo, niveles calóricos, nutrientes | **Pasan tal cual**: son los datos clínicos relevantes (las combinaciones raras, según el consentimiento: §5.2) |
| Texto libre del paciente (observaciones, notas) | **No entra** en la primera versión: no se puede garantizar que no contenga nombres |

La correspondencia código ↔ paciente solo existe en memoria del servidor durante la petición.

### 5.2 Combinaciones raras: entran con el consentimiento del paciente

Una dieta o un alérgeno muy poco frecuente, junto con una categoría de edad, puede permitir rastrear a un
paciente para quien vea el prompt. Son, a la vez, los datos que más valor dan al apoyo de la IA. Decisión del equipo:
**entran en el prompt solo si el paciente dio su permiso** para el uso de sus datos menos sensibles dentro de la
clínica, en el soporte de IA.

| Paciente | Qué entra en el prompt |
|---|---|
| **Con consentimiento** (`ConsentimientoIA` = sí) | Todos los datos clínicos, incluidas las combinaciones raras (§5.1) |
| **Sin consentimiento** (por defecto) | Los mismos datos, pero las combinaciones que aparecen en menos de `IA:KMinimo` pacientes (propuesta: 5) se generalizan o se omiten, y se anota en `Advertencias` de `ResultadoDeContexto` |

- El **consentimiento es un dato del paciente**: sí/no, fecha y quién lo registró. **El defecto es «no»**, y se puede
  revocar; al revocarlo deja de aplicarse desde la siguiente petición (la caché no lo impide, porque su clave es el
  hash del prompt ya construido).
- La decisión la toma el `TransformadorDePaciente` (§4), con el mismo código para todos los proveedores.
- **Implementado en #334:** `Paciente` tiene `ConsentimientoIA` (por defecto `false`), `FechaConsentimientoIA` y
  `RegistradoPorUsuarioId`; un paciente sin fecha cuenta como `NoRegistrado` (equivale a «sin consentimiento»). Se
  registra y se revoca con `POST`/`DELETE /api/pacientes/{id}/consentimiento-ia` (política `NutricionistaOAdmin`; el
  nutricionista, solo si atiende al paciente, es decir, si está autorizado en alguna de sus dietas, #478), y se
  gestiona desde el detalle del paciente en la UI. `ExplicadorIA` arma el `PacienteSnapshot` con el estado real.
- Además, el prompt nunca se registra (§3). Con **Ollama local** no sale del servidor.

### 5.3 Transformador de paciente (`TransformadorDePaciente`)

Función pura, sin DI, reloj, repositorios ni estado mutable. Recibe un `PacienteSnapshot` con:
- id, nombre, edad, sala, fechas exactas, consentimiento y datos clínicos tipados (dietas y alérgenos).
- **No existe campo de texto libre.**

Los snapshots nunca salen del servidor: `ContextoDeCaso.Pacientes` es `internal` y `[JsonIgnore]`, y el `ToString` de
`PacienteSnapshot` solo muestra conteos (no nombre, ids, edad, sala, fechas ni datos clínicos). Los mensajes de error del
transformador tampoco incluyen el valor clínico, porque pueden acabar en logs.

`EstadoConsentimientoIA` tiene `NoRegistrado`, `No` y `Si`. El valor omitido es `NoRegistrado`, tratado igual que `No`.

Cada dato clínico transformado es un `DatoClinicoTransformado` con **solo** `Tipo` (`Dieta` o `Alergeno`) y
`ValorFinal`. No conserva el nombre ni el tipo clínico originales ni el conteo: si el valor se generalizó, nada en el
objeto, en su JSON ni en su `ToString` permite recuperarlo, y un conteo bajo (p. ej. 1) delataría que el dato es raro.
La combinación para el conteo es rango de edad + tipo + valor clínico, y el conteo es de pacientes distintos de todo el
sistema. El cálculo del conteo queda para los proveedores; #324 solo lo recibe a través de la función de frecuencia.

- Conteo ausente equivale a 0.
- Conteo negativo o `KMinimo < 2` lanza error antes de producir salida.
- Con consentimiento `Si`, el valor pasa.
- Sin consentimiento, si el conteo es menor que K, sustituirlo por el marcador fijo
  «dato clínico no detallado por privacidad» y emitir la advertencia fija
  «Se generalizó información clínica poco frecuente por privacidad.»
  - La advertencia **nunca incluye el valor, nombre, id ni tipo concreto**.
  - El marcador **nunca significa ausencia**.
- Con conteo >= K, el valor pasa.

El resultado solo contiene: referencia opaca, rango de edad, datos clínicos transformados, fechas relativas y advertencias.
**Nunca** nombre, Guid, sala, edad exacta ni texto libre.

#### Edades y fechas

Rangos exactos: 0-12, 13-17, 18-39, 40-64 y 65+. Edad negativa falla.
Fechas se expresan respecto a `FechaReferencia` como «hoy», «hace N días» o «dentro de N días».
«Semana N del menú» queda para el proveedor que conozca el inicio del menú.

### 5.4 Red de seguridad: `AuditorDePrompt`

Después de construir el texto y antes de enviarlo, un auditor determinista comprueba que **no contiene**:
- ningún `Guid`;
- el **nombre completo del paciente del caso en todo el prompt** (sistema, bloques y pregunta). La comparación no
  distingue mayúsculas ni tildes, pero **la eñe conserva su identidad**: «Peña» no equivale a «pena»;
- el **nombre o los apellidos sueltos del paciente, solo en la pregunta libre del nutricionista**. Se separan las
  partes por espacios, guiones y apóstrofos; se ignoran las partículas «de», «la», «del», «los», «las», «y», «von»,
  «van», «der» y «den», y cada parte restante debe aparecer como palabra completa, no como subcadena. Esta detección
  **no se aplica a los bloques de datos del sistema** (ítems, dietas, etc.), porque sus nombres clínicos pueden
  coincidir legítimamente con una parte de un nombre («Arroz blanco» con una paciente «Ana Blanco»). La excepción no
  reduce la protección del nombre completo, que sigue prohibido en todo el prompt;
- la **sala del paciente en todo el prompt**, sin distinguir mayúsculas ni tildes y como palabra completa. Los
  límites admiten separadores no alfanuméricos dentro o al final de su nombre, como paréntesis, corchetes o guiones;
- la **edad exacta solo en forma «N años»**, para no confundir el número suelto con cifras legítimas de los bloques;
- ninguna cadena con forma de clave o token (`sk-…`, cabeceras `Authorization`).

Si encuentra algo, **aborta la llamada** con `AsistenteIANoDisponibleException` y deja una advertencia: no envía.

### 5.5 Pruebas de privacidad

- Por proveedor: serializa el bloque y falla si hay `Guid`, nombre, edad en años o sala.
- Del constructor: con un paciente de prueba cuyos datos se conocen, el prompt completo no contiene ninguno.
- Del auditor: casos que deben abortar (nombre embebido, `Guid`, clave) y casos limpios.
- Enlaza con la protección de datos de la línea de seguridad (#293).

## 6. Confiabilidad: la salida solo puede decir lo que está en la entrada

Es el requisito central de «explicaciones confiables».

1. **Prompt restringido:** el modelo usa solo los bloques dados, no inventa cifras, no diagnostica, y marca como
   «a confirmar por el nutricionista» lo que sea una sugerencia.
2. **`VerificadorDeCifras` (determinista, después del LLM; #327):** extrae los números del texto y comprueba que
   cada uno está en la entrada: en `Cifras` de algún bloque o en su `Resumen`, que es el texto que recibió el
   modelo (así un rango de edad «18-39» o «hace 3 días» no se rechazan). Si alguno no aparece, la respuesta se
   **descarta** y se cae al determinista, o, donde no hay determinista (`SugerirAcciones` y `GuionParaPaciente`), se responde «IA no disponible» (§7, 503 en §11.1; #330).
   Los números de los bloques van con coma decimal y a lo sumo un decimal («31,5 g», #336), así que el verificador
   lee la coma como separador decimal.

   ```csharp
   ResultadoDeVerificacion VerificadorDeCifras.Verificar(
       string respuesta, IEnumerable<double> cifras, IEnumerable<string>? textosDeEntrada = null);
   // EsConfiable; CifrasNoVerificadas (tal como aparecen en el texto)
   ```

   - **Tolerancia de redondeo:** según los decimales escritos, como mucho media unidad de la última cifra («46» vale
     para 45,6; «45,7» para 45,68; «3,66» no vale para 3,6666). Se compara el valor absoluto.
   - **Formatos:** decimal con coma o punto, también sin cero inicial («,5» es 0,5); separador de miles
     («1.234,5», «1,234.5»); si un número admite dos lecturas («1.234»), basta con una.
   - **Porcentajes** («45 %», «45 por ciento»): valen para la cifra 45 y para 0,45. Un número sin «%» no se lee
     como fracción.
   - **Se ignoran:** marcadores de lista al principio de línea («1.», «2)»), ordinales («1.º», «2ª», «3er»),
     numeración en palabras («Paso 2», «punto 3», «opción 1») y números pegados a letras o unidos por guion a una
     palabra («P1», «reporte-4», «B12»).
   - **No se detectan** los números escritos con letras («tres»). Una fecha absoluta se rechaza: la entrada solo lleva
     fechas relativas (§5). Los miles con espacio («1 234») se leen como dos números y los dígitos no ASCII («٤٥»)
     no se interpretan: en ambos casos la cifra se rechaza, que es lo seguro. El verificador nunca lanza por el
     contenido de la respuesta.
   - Recibe números y textos sueltos para no depender del tipo del bloque: quien orquesta (#330) le pasa
     `bloques.SelectMany(b => b.Cifras.Values)` y `bloques.Select(b => b.Resumen)`.
3. **Trazabilidad:** `FuentesUsadas` dice qué bloques entraron; la UI los muestra.
4. **Aviso fijo** en la UI: «generado con asistencia de IA, revisado por el nutricionista».
5. Las sugerencias son **borradores**: nada se aplica solo ni se guarda en la base.

## 7. Camino determinista

Existe para `ExplicarAnalisis` sobre `valoracion` + `aceptacion` (plantilla desde los números): es lo que ve el
paciente y el *fallback* del nutricionista. `SugerirAcciones` y `GuionParaPaciente` **no tienen determinista**: con la
IA apagada, caída o descartada por el auditor o el verificador devuelven «IA no disponible», no un texto inventado.

La plantilla la arma `GeneradorDeterminista` (#328, `Menus.Application/IA/Orquestacion/`):

| Parte | Qué dice | De dónde sale |
|---|---|---|
| `Resumen` | El resultado («Buena», 4 de 5) como favorable, intermedio o desfavorable respecto del valor intermedio (3), y la aceptación global como alta (≥ 75 %), media (≥ 50 %) o baja | `valoracion.valor`, `valoracion.maximo`, `aceptacion.global.*` |
| Sección «Resultado» | La escala de 1 a 5 y dónde queda el resultado | `valoracion.*` |
| Sección «Aceptación del menú» | La tasa global, la de cada nivel calórico con consumos y, si hay más de uno y no son iguales, el peor aceptado | `aceptacion.global.*`, `aceptacion.nivel.{nivel}.*` |
| Sección «Ítems rechazados» | Los más rechazados, o que no se rechazó ninguno | La última frase del `Resumen` de `aceptacion` (los nombres no caben en `Cifras`) y `aceptacion.global.*` |

- **Sin datos:** sin ninguno de los dos bloques, dice que todavía no hay datos suficientes; con la valoración pero sin
  consumos hasta el día de la valoración, lo dice en lugar de explicar la aceptación.
- **Sin recomendaciones ni causas:** no aconseja ni interpreta, para no inventar. `Recomendaciones` va vacía.
- **Estable:** el mismo bloque da siempre el mismo texto, sin depender de la cultura del servidor. Un bloque sin las
  cifras que necesita se trata como si no estuviera.

## 8. Configuración: `IAOptions` (sección `IA`)

| Clave | Tipo | Defecto | Nota |
|---|---|---|---|
| `Habilitada` | bool | `false` | Con `false` no se instancia el cliente real |
| `BaseUrl` | string | `http://localhost:11434/v1` | Ollama local |
| `Model` | string | (a fijar al probar) | Modelo de Ollama; se elige según la máquina que lo ejecute |
| `ApiKey` | string | vacío | Solo por `user-secrets` o variable de entorno (#295, #307); solo en la cabecera HTTP |
| `TimeoutSegundos` | int | 30 | Al vencer: `AsistenteIANoDisponibleException` |
| `MaxBloques` | int | 4 | §4 |
| `MaxCaracteresDeContexto` | int | 6000 | §4 |
| `VersionDePrompt` | string | `v1` | Entra en la clave de caché |
| `KMinimo` | int | 5 | §5.2, solo para pacientes sin consentimiento |
| `Terminos:Version` | string | (vacío) | Versión de los términos que se aceptaron (§8.1) |
| `Terminos:AceptadoPor` | string | (vacío) | Persona que configuró el proveedor y asume la responsabilidad |
| `Terminos:Fecha` | fecha | (vacía) | Fecha de aceptación |
| `Terminos:RetencionDesactivada` | bool | `false` | Confirma que desactivó la retención y el entrenamiento en su proveedor |

### 8.1 Términos de uso y condiciones de la configuración de IA

Quien configura una `ApiKey` de un proveedor **externo** (cualquier `BaseUrl` que no sea local) asume la
responsabilidad de ese envío de datos. **Para habilitarlo debe aceptar estos términos por configuración**; el
sistema no arranca la IA externa sin ellos (falla cerrado, con un mensaje claro). Con `BaseUrl` local (Ollama) no
se exigen, porque nada sale del servidor.

- `IA:Habilitada = true` con proveedor externo **exige** `Terminos:Version` igual a la vigente, `Terminos:AceptadoPor`,
  `Terminos:Fecha` y `Terminos:RetencionDesactivada = true`. Si falta uno, la validación de opciones al arrancar falla.
- La aceptación queda en el registro de arranque (quién, cuándo, versión), sin el valor de la clave.
- Si cambia el texto de los términos, sube `Version` y hay que aceptarlos de nuevo.

Texto vigente (versión `1`):

> **Términos de uso de la integración de IA**
>
> 1. Al configurar un proveedor de IA externo, usted autoriza que el sistema envíe a ese proveedor **texto
>    construido a partir de datos clínicos de pacientes**. Los datos personales (nombre, identificadores, edad exacta,
>    sala, fechas exactas) se transforman o se eliminan antes del envío, pero **los datos clínicos no se alteran** y,
>    en pacientes con consentimiento, pueden incluir combinaciones poco frecuentes que permitirían reconocerlos.
> 2. Usted es responsable de **desactivar en su proveedor la retención de datos y el uso de los mensajes para
>    entrenamiento**, y de confirmarlo en `Terminos:RetencionDesactivada`.
> 3. Usted es responsable de la custodia de la clave: no puede incluirse en el repositorio ni en registros, y
>    quien la ponga en una configuración compartida responde de su uso.
> 4. Solo deben usarse con la IA los datos de pacientes que **dieron su consentimiento** o a los que se aplica la
>    generalización de §5.2. No desactive esa regla.
> 5. Las respuestas de la IA son **borradores** que revisa un nutricionista. El sistema no sustituye su criterio ni
>    toma decisiones clínicas.
> 6. Este sistema es un proyecto académico, desarrollado con las prácticas de un despliegue real. En él se usan
>    datos ficticios; con datos reales, este texto aplica en su totalidad.

## 9. Caché (Redis, vía el `ICache` existente)

- **Clave:** `ia:{tarea}:{modo}:{VersionDePrompt}:{sha256(prompt final)}`, con `modo` = `determinista` o `llm`.
- La clave es un hash del prompt ya transformado: si cambian los datos cambia la clave y no hace falta invalidar
  a mano. El TTL (propuesto: 24 h) solo limpia claves huérfanas.
- Lo que se guarda es la `RespuestaIADto` (texto ya verificado), nunca el prompt. No se cachean las respuestas con `Pregunta` libre.
- Un fallo de Redis no impide responder (contrato de `ICache`). La clave no contiene ningún identificador.

## 10. Pruebas

- Manejadores y endpoint con un `IAsistenteIA` falso. **Cero llamadas reales al proveedor en CI.**
- Adaptador con `HttpClient` simulado: éxito, timeout, respuesta vacía, 5xx; y que la `ApiKey` va solo en la cabecera.
- `VerificadorDeCifras`: cifra inventada (rechaza) y cifra redondeada (acepta); coma y punto decimal, porcentajes,
  números ignorados y números del `Resumen` (`VerificadorDeCifrasTests`).
- Las pruebas de privacidad de §5.5, con y sin consentimiento (la combinación rara entra solo con él).
- Validación de opciones: proveedor externo sin términos aceptados no arranca; con Ollama local sí.
- La demo y las pruebas manuales usan **Ollama**, que se ejecuta en otra máquina (`IA:BaseUrl`).
- **Spike (#297):** con 2 o 3 valoraciones reales se mide la latencia, el porcentaje de respuestas que pasan el
  `VerificadorDeCifras` y una nota de calidad de 1 a 5 que pone un nutricionista del equipo.

## 11. Contrato HTTP

Rutas, cuerpos y errores de los endpoints de IA, congelados para que el back (#331) y la UI (#332) trabajen contra el
mismo texto. Los tipos (`TareaIA`, `RespuestaIADto`, `SeccionDto`) son los de §3; los bloques y sus valores por
defecto, los de §4; qué tareas tienen camino determinista, §7. El JSON usa las convenciones de la API actual
(camelCase, enums como texto). Cambiar una ruta o un campo exige cambiar primero este documento.

### 11.1 `POST /api/ia/consultas`: el nutricionista pide una tarea de IA

- **Autorización:** `Politicas.SoloNutricionista`. Un paciente o el Admin reciben 403; sin token, 401. Además, un nutricionista solo consulta casos de las dietas en las que está autorizado (RF-07): si no lo está en la dieta del menú de la valoración, 403.
- **Cuerpo:**

```json
{
  "tarea": "ExplicarAnalisis",
  "valoracionId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "bloques": ["valoracion", "aceptacion"],
  "pregunta": "¿Por qué el resultado bajó respecto a la última vez?"
}
```

| Campo | Tipo | Obligatorio | Regla |
|---|---|---|---|
| `tarea` | `"ExplicarAnalisis"` \| `"SugerirAcciones"` \| `"GuionParaPaciente"` | sí | Cualquier otro valor: 422 |
| `valoracionId` | guid | sí | Identifica el caso. Si no existe: 404 |
| `bloques` | lista de texto (la `Fuente` del bloque: `valoracion`, `aceptacion`, `reporte-1`…, `ficha`, `menu`, `dieta`) | no | Omitido o vacío: se usan los valores por defecto de la tarea (contrato §4). Una fuente que no existe: 422. Una fuente que existe pero no tiene datos para el caso se omite y se avisa en `advertencias`. Si hay más de `IA:MaxBloques`, se descartan los de menor prioridad y se avisa en `advertencias` (no es error) |
| `pregunta` | texto | no | Solo en `ExplicarAnalisis` y `SugerirAcciones`; con `GuionParaPaciente`: 422. Máximo 500 caracteres: si se pasa, 422 |

- **200:** `RespuestaIADto`:

```json
{
  "resumen": "…",
  "secciones": [ { "titulo": "…", "texto": "…" } ],
  "recomendaciones": ["…"],
  "advertencias": ["…"],
  "fuentesUsadas": ["valoracion", "aceptacion"],
  "generadoPorIA": true
}
```

  Las listas nunca son `null`. `generadoPorIA` es `true` solo si el texto salió del modelo; es `false` cuando se devolvió el camino determinista (`ExplicarAnalisis` con la IA apagada, caída o descartada por el auditor o el verificador). La UI decide el aviso según este campo. En `GuionParaPaciente`, `secciones` son los pasos del guion.
- **Errores** (siempre `ProblemDetails`, sin revelar prompt, configuración ni proveedor):

| Código | Cuándo |
|---|---|
| 401 | Sin token |
| 403 | El rol no es nutricionista, o el nutricionista no está autorizado en la dieta del menú de la valoración (RF-07) |
| 404 | La valoración no existe, o no existe su menú (el 404 va antes que el 403 de RF-07) |
| 422 | Entrada inválida (tarea, bloque, pregunta) |
| 503 | `SugerirAcciones` o `GuionParaPaciente` con la IA apagada, caída o descartada (§7: no hay determinista). El `detail` es un mensaje claro para mostrar al nutricionista, p. ej. «La IA no está disponible ahora». `ExplicarAnalisis` **no** da 503: cae al determinista y responde 200 con `generadoPorIA: false` |

### 11.2 `GET /api/valoraciones/{id}/explicacion`: la explicación determinista de una valoración

- **Autorización:** como `GET /api/valoraciones/{id}`: la ven el paciente valorado y el personal (nutricionista o Admin). La comprobación va en el caso de uso, porque la ruta lleva el id de la valoración y no el del paciente. Otro paciente: 403.
- **Sin cuerpo ni parámetros.** Nunca llama al modelo: es la plantilla desde los números de la valoración y de la aceptación (§7), así que el paciente masivo no genera llamadas al LLM.
- **200:** `RespuestaIADto` con `generadoPorIA: false` siempre.
- **Errores:** 401, 403 (paciente que no es el valorado), 404 (la valoración no existe). No hay 503.

**Fuera de este contrato:** límite de peticiones (429), paginación, envío de la respuesta por partes (la respuesta llega
completa) y los reportes (#335). El consentimiento del paciente (#334) ya está implementado como dato del paciente
(§5.2). Un bloque nuevo entra por `bloques` sin cambiar las rutas.

**Para quien implemente:** las rutas y errores de arriba son los criterios de aceptación de #331. Entran en
`AutorizacionEnLaApiTests` y en `docs/seguridad/matriz-rbac.md`, y se documentan con `ProducesResponseType` como el
resto de controladores. #332 puede construir el cliente contra datos de prueba con estas formas antes de que #331 esté en `main`.

## Dependencias fuera de este documento

- **Consentimiento del paciente (§5.2):** implementado en #334 como campo de `Paciente`, con su migración, los
  endpoints `POST`/`DELETE /api/pacientes/{id}/consentimiento-ia` y la tarjeta en el detalle del paciente.
- Los términos de uso (§8.1) son una propuesta: no son asesoría jurídica.
