# ADR-018: Confección manual de menús: la compatibilidad se advierte, no se bloquea

**Estado:** Aceptado (confirmado por el equipo el 2026-12-09)
**Fecha:** 2026-12-03 (#393)

## Contexto

RF-11 pide que el nutricionista arme un menú eligiendo los ítems a mano y, si reemplaza a uno rechazado, que quede vinculado a ese dictamen. El issue #393 añade que los ítems sean «compatibles con las restricciones de la dieta». El informe, en cambio, dice en §4.5 que la base **no restringe** que un menú incluya ítems de un grupo prohibido: el cumplimiento se verifica y se dictamina (RF-12), no se impide al crear. Además, §4.5 promete un mapa configurable restricción→alérgeno que todavía no existe en el repo, así que la compatibilidad alérgica de una dieta con restricciones no se puede calcular.

## Decisión

1. **`ConfeccionarMenuManual` evalúa la compatibilidad mediante `ICompatibilidadEvaluador`** (Application, registrada en `AddApplication`), y el resultado son **advertencias no bloqueantes**: la respuesta es `201 { id, advertencias }` aunque las haya.
2. El evaluador devuelve una advertencia por: ítem de grupo prohibido por la dieta; ingrediente (relacional) de un plato de grupo prohibido; ficha ausente, sin alérgenos registrados o incompleta; fallo de lectura de la ficha (Mongo caído, etc.); y, **siempre**, una advertencia general si la dieta tiene restricciones, porque sin el mapa de §4.5 la compatibilidad alérgica es indeterminada. Un fallo de lectura se registra sin datos clínicos y se degrada a advertencia; nunca es un 500 ni equivale a «sin alérgenos». `OperationCanceledException` sí se propaga.
3. El vínculo con el menú rechazado se registra **en el mismo manejador** con `Menu.RegistrarComoReemplazo` y un único `CommitAsync` (RS-17/18/19, RK-15), sin despachar `RegistrarReemplazoHandler`: así el menú y su vínculo se crean o fallan juntos.
4. Los parámetros automáticos (`CantidadTotalAlimentos`, distribución, cobertura de grupos) se **derivan de los ítems elegidos**; el cliente no los envía.

## Decisión sobre bloquear

El issue pide ítems compatibles; aquí solo se advierte. El equipo confirmó que **no se bloquea**. Si más adelante decide **bloquear** (409/422) los ítems de grupos prohibidos, el cambio es local: el manejador pasa a rechazar cuando el evaluador devuelva advertencias de grupo prohibido (las de ficha o de restricciones seguirían siendo informativas). Mientras no cambie esa decisión, rige lo descrito arriba.

## Alternativas consideradas

| Alternativa | Razón de descarte |
|---|---|
| Bloquear la creación si hay un ítem de grupo prohibido | El informe §4.5 no lo impone y el dictamen RF-12 existe para eso; el equipo lo descartó al confirmar este ADR |
| Inventar un mapa restricción→alérgeno en #393 | §4.5 lo define como configuración; inventarlo aquí daría falsas garantías clínicas |
| Reutilizar `RegistrarReemplazoHandler` tras crear el menú | Dos transacciones: podría quedar un menú creado sin vínculo |

## Consecuencias

- ✅ Todo menú manual pasa por el mismo flujo de dictamen que el automático.
- ✅ Una dieta con restricciones produce siempre la misma advertencia general hasta que exista el mapa de §4.5; es deliberado, no un defecto.
- ⚠️ El evaluador solo lo usa este caso de uso; si la generación automática lo necesitara, habría que revisar su contrato.
