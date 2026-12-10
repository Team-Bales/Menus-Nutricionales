# ADR-020: Clientes HTTP del catálogo por recurso y base `ClienteDeCatalogo`

**Estado:** Aceptado
**Fecha:** 2026-12-08 (#529, PR #542)

## Contexto

El contrato único `ICatalogoApi` de la decisión 1 del [ADR-013](ADR-013-cliente-catalogo-actor-header-nginx.md) reunía alimentos, platos, dietas, fichas nutricionales, nomencladores y restricciones. Las páginas que solo necesitaban un recurso dependían también de todos los demás, y cualquier cambio en un recurso modificaba el mismo contrato y su implementación. El #529 pide dividir esa dependencia sin cambiar las rutas HTTP ni el comportamiento visible.

Al separar los contratos aparece además una abstracción nueva: las seis implementaciones comparten la configuración JSON, el manejo de respuestas y errores, y la construcción de rutas paginadas. Hace falta decidir dónde reside esa lógica para no duplicarla.

## Decisiones

1. **Cada recurso del catálogo tiene su propio contrato y cliente HTTP.** `IAlimentosApi`, `IPlatosApi`, `IDietasApi`, `IFichasNutricionalesApi`, `INomencladoresApi` e `IRestriccionesApi` se registran por separado en DI y las páginas inyectan únicamente los contratos que usan. Esta decisión sustituye la decisión 1 del [ADR-013](ADR-013-cliente-catalogo-actor-header-nginx.md).
   - Las rutas, los cuerpos JSON y el tratamiento observable de errores se conservan.
   - Las pruebas bUnit pueden seguir usando falsos en memoria, ahora contra los contratos por recurso, sin levantar un servidor.
2. **`ClienteDeCatalogo` es la base abstracta de los seis clientes HTTP.** Concentra las operaciones compartidas de GET y envío JSON, la deserialización, la conversión de respuestas fallidas en `ApiException` y los constructores de rutas comunes. Los clientes concretos contienen solo las operaciones y rutas de su recurso.
   - *Por qué una base y no seis copias:* la serialización y el tratamiento de errores deben comportarse igual en todos los recursos; una única implementación evita que esas reglas diverjan.
   - *Límite:* la base no expone un contrato general del catálogo ni se inyecta en las páginas; es un detalle compartido de las implementaciones HTTP.

## Alternativas consideradas

| Alternativa | Razón de descarte |
|---|---|
| Mantener `ICatalogoApi` como contrato único | Conserva dependencias innecesarias en las páginas y concentra en una interfaz los cambios de seis recursos |
| Extraer solo interfaces y duplicar la infraestructura HTTP en cada cliente | Repite serialización, errores y construcción de rutas, con riesgo de comportamientos distintos entre recursos |
| Que las páginas usen `HttpClient` directamente | Acopla la UI a HTTP/JSON y obliga a las pruebas bUnit a simular transporte HTTP |

## Consecuencias

- ✅ Las dependencias de cada página declaran el recurso que realmente utiliza y los contratos pueden evolucionar por separado.
- ✅ `ClienteDeCatalogo` define una sola vez el comportamiento HTTP/JSON común; un cliente nuevo de un recurso debe reutilizarla en vez de copiarla.
- ✅ Las pruebas de transporte se organizan por recurso y las pruebas bUnit sustituyen por separado los contratos que necesita cada pantalla.
- ⚠️ La herencia queda limitada a infraestructura compartida: no debe convertirse en una vía para reintroducir un catálogo único ni para añadir operaciones de un recurso concreto a la base.
