using Proyecto.Api.Services;

namespace Proyecto.Tests;

/// <summary>Criterio 3 de la ola 3.</summary>
public class CodigoSeguimientoTests
{
    [Fact]
    public void Genera_8_caracteres_solo_del_alfabeto_sin_ambiguos()
    {
        const string permitidos = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // escrito acá a propósito, no tomado del código

        for (var i = 0; i < 1000; i++)
        {
            var codigo = CodigoSeguimiento.Generar();
            Assert.Equal(8, codigo.Length);
            Assert.All(codigo, c => Assert.Contains(c, permitidos));
        }
    }

    [Fact]
    public void Los_codigos_no_se_repiten_en_la_practica()
    {
        var codigos = Enumerable.Range(0, 1000).Select(_ => CodigoSeguimiento.Generar()).ToHashSet();
        Assert.Equal(1000, codigos.Count); // 32^8 combinaciones: repetir uno en 1000 sería casi imposible
    }

    [Fact]
    public void Se_muestra_con_guion_en_el_medio() =>
        Assert.Equal("K7QM-3XPA", CodigoSeguimiento.Formatear("K7QM3XPA"));
}
