using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WebApi.Controllers.v1;
using WebApi.Domain.Model;
using WebApi.Infrastructure;

namespace Vendas.IntegrationTests.Unitarios;

public sealed class ProjecaoTests : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly SqliteContext db;

    public ProjecaoTests()
    {
        connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite(connection).Options;
        db = new SqliteContext(options);
        db.Database.EnsureCreated();
    }

    [Theory]
    [InlineData("999")]
    [InlineData("9999")]
    [InlineData("ano")]
    public async Task DeveRejeitarAnoInvalido(string ano)
    {
        var controller = new ProjecaoController(db, NullLogger<ProjecaoController>.Instance);

        var resultado = await controller.Add(new Projecao { Ano = ano, Valor = 100 });

        Assert.IsType<BadRequestObjectResult>(resultado);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2147483648)]
    public async Task DeveRejeitarValorInvalido(long valor)
    {
        var controller = new ProjecaoController(db, NullLogger<ProjecaoController>.Instance);

        var resultado = await controller.SaveByYear(
            2026,
            new ProjecaoController.MetaAnualRequest { Valor = valor },
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(resultado);
    }

    [Fact]
    public async Task DeveAtualizarMetaExistente()
    {
        db.Projecoes.Add(new Projecao { Ano = "2026", Valor = 100 });
        await db.SaveChangesAsync();
        var controller = new ProjecaoController(db, NullLogger<ProjecaoController>.Instance);

        var resultado = await controller.SaveByYear(
            2026,
            new ProjecaoController.MetaAnualRequest { Valor = 250 },
            CancellationToken.None);

        Assert.IsType<NoContentResult>(resultado);
        db.ChangeTracker.Clear();
        Assert.Equal(250, db.Projecoes.Single(p => p.Ano == "2026").Valor);
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }
}
