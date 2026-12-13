using System.Text.Json;
using System.Text.Json.Serialization;

namespace Menus.Application.GeneracionDeMenus;

/// <summary>
/// Convierte <see cref="EstrategiaDeGeneracion"/> entre su nombre en texto y sus valores numéricos definidos.
/// Acepta nombres de cadena ("Aleatoria", "EquilibradaPorNivelCalorico") y los enteros ya definidos (0 y 1),
/// como lo hacía la API antes del conversor global de #540. Rechaza los valores que no corresponden a un
/// valor definido (p. ej. "99" como cadena o 99 como entero) para que el enlace del cuerpo falle con 400 en
/// lugar de dejar pasar un valor de enum indefinido y derivar en un 500 dentro del caso de uso.
/// </summary>
public sealed class ConversorDeEstrategiaDeGeneracion : JsonConverter<EstrategiaDeGeneracion>
{
    /// <inheritdoc/>
    public override EstrategiaDeGeneracion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var texto = reader.GetString();
            if (Enum.TryParse<EstrategiaDeGeneracion>(texto, ignoreCase: true, out var estrategia)
                && Enum.IsDefined(typeof(EstrategiaDeGeneracion), estrategia))
            {
                return estrategia;
            }
            throw new JsonException($"'{texto}' no es un valor valido de {nameof(EstrategiaDeGeneracion)}.");
        }

        if (reader.TokenType == JsonTokenType.Number)
        {
            var valor = reader.GetInt32();
            if (Enum.IsDefined(typeof(EstrategiaDeGeneracion), valor))
            {
                return (EstrategiaDeGeneracion)valor;
            }
            throw new JsonException($"El entero {valor} no es un valor valido de {nameof(EstrategiaDeGeneracion)}.");
        }

        throw new JsonException($"Se esperaba un nombre o un entero de {nameof(EstrategiaDeGeneracion)} y se encontro {reader.TokenType}.");
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, EstrategiaDeGeneracion valor, JsonSerializerOptions options)
        => writer.WriteNumberValue((int)valor);
}
