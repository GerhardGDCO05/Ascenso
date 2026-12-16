using System.Text.Json;
using Ascenso.Plataforma.Application.IntegracionEventos;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.IntegracionEventos;

public sealed class EventoIntegracionTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 21, 50, 0, TimeSpan.Zero);

    [Fact]
    public void SerializarJson_ConSobreCompleto_UsaPropiedadesCamelCaseYOmiteAccionNula()
    {
        // Arrange
        var eventId = Guid.Parse("01900000-0000-7000-8000-000000000301");
        var aggregateId = Guid.Parse("01900000-0000-7000-8000-000000000302");
        var correlationId = Guid.Parse("01900000-0000-7000-8000-000000000303");

        var sobre = new EventoIntegracion<PayloadEjemplo>
        {
            EventId = eventId,
            OccurredAt = _ahoraUtc,
            CorrelationId = correlationId,
            Producer = "ms-plt",
            AggregateId = aggregateId,
            AggregateVersion = 2,
            AccionEsperada = null,
            Payload = new PayloadEjemplo("ACTIVO")
        };

        // Act
        var json = JsonSerializer.Serialize(sobre);

        // Assert
        json.Should().Contain($"\"eventId\":\"{eventId}\"");
        json.Should().Contain("\"producer\":\"ms-plt\"");
        json.Should().Contain($"\"aggregateId\":\"{aggregateId}\"");
        json.Should().Contain("\"aggregateVersion\":2");
        json.Should().NotContain("\"accionEsperada\"");
    }

    private sealed record PayloadEjemplo(string Estado);
}
