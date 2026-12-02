using System.Net;
using System.Net.Http.Json;

namespace Proyecto.Tests;

public class SaludTests(SitioFactory factory) : IClassFixture<SitioFactory>
{
    private readonly HttpClient _cliente = factory.CreateClient();

    private sealed record SaludRespuesta(string Estado, string Version);

    [Fact]
    public async Task Salud_responde_ok_y_la_version()
    {
        var respuesta = await _cliente.GetAsync("/api/salud");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<SaludRespuesta>();
        Assert.NotNull(cuerpo);
        Assert.Equal("ok", cuerpo.Estado);
        Assert.False(string.IsNullOrWhiteSpace(cuerpo.Version));
    }

    [Fact]
    public async Task Ruta_de_Angular_devuelve_index_html()
    {
        var respuesta = await _cliente.GetAsync("/cualquier-cosa");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(SitioFactory.MarcaIndex, await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ruta_de_API_inexistente_devuelve_404_y_no_index_html()
    {
        var respuesta = await _cliente.GetAsync("/api/no-existe");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.DoesNotContain(SitioFactory.MarcaIndex, await respuesta.Content.ReadAsStringAsync());
    }
}
