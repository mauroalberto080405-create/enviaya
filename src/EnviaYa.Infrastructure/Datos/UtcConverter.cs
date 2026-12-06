using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EnviaYa.Infrastructure.Datos;

/// <summary>
/// SQL Server guarda datetime2 sin zona horaria, así que EF devuelve DateTime con
/// Kind = Unspecified. Todas nuestras fechas son UTC: este convertidor lo marca al leer,
/// para que el JSON salga con "Z" y nadie las confunda con hora local.
/// </summary>
public class UtcConverter() : ValueConverter<DateTime, DateTime>(
    alGuardar => alGuardar.Kind == DateTimeKind.Utc ? alGuardar : alGuardar.ToUniversalTime(),
    alLeer => DateTime.SpecifyKind(alLeer, DateTimeKind.Utc));
