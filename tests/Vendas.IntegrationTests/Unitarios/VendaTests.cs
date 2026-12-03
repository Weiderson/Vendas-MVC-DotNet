using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using WebApi.Controllers.v1;
using WebApi.Domain.Model;
using WebApi.Infrastructure;

namespace Vendas.IntegrationTests.Unitarios;

public sealed class VendaTests : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly SqliteContext db;

    public VendaTests()
    {
        connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<SqliteContext>().UseSqlite(connection).Options;
        db = new SqliteContext(options);
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task DeveRejeitarVendaComDataFutura()
    {
        var controller = new VendaController(db, NullLogger<VendaController>.Instance);
        var venda = VendaValida();
        venda.DtInclusao = DateTime.Today.AddDays(1);

        var resultado = await controller.Add(venda);

        var erro = Assert.IsType<BadRequestObjectResult>(resultado);
        Assert.Contains("futura", Assert.IsType<string>(erro.Value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task DeveRejeitarValorNaoPositivo(decimal valor)
    {
        db.Vendedores.Add(VendedorAtivo());
        await db.SaveChangesAsync();
        var vendedorId = db.Vendedores.Single().Id!.Value;
        var controller = new VendaController(db, NullLogger<VendaController>.Instance);

        var resultado = await controller.Add(new Venda
        {
            VendedorId = vendedorId,
            Descricao = "Venda",
            Valor = valor,
            DtInclusao = DateTime.Today
        });

        Assert.IsType<BadRequestObjectResult>(resultado);
    }

    [Fact]
    public async Task DeveRejeitarVendaDeVendedorInativo()
    {
        var vendedor = VendedorAtivo();
        vendedor.Situacao = "Inativo";
        db.Vendedores.Add(vendedor);
        await db.SaveChangesAsync();
        var controller = new VendaController(db, NullLogger<VendaController>.Instance);

        var resultado = await controller.Add(VendaValida(vendedor.Id!.Value));

        Assert.IsType<BadRequestObjectResult>(resultado);
    }

    [Fact]
    public async Task DeveBloquearEdicaoDeVendaQuandoVendedorEstaInativo()
    {
        var vendedor = VendedorAtivo();
        vendedor.Situacao = "Inativo";
        db.Vendedores.Add(vendedor);
        db.Vendas.Add(VendaValida());
        await db.SaveChangesAsync();
        var venda = db.Vendas.Single();
        var controller = new VendaController(db, NullLogger<VendaController>.Instance);

        var resultado = await controller.Update(new Venda
        {
            Id = venda.Id,
            VendedorId = vendedor.Id!.Value,
            Descricao = "Alterada",
            Valor = 200,
            DtInclusao = DateTime.Today
        });

        Assert.IsType<BadRequestObjectResult>(resultado);
    }

    private static Venda VendaValida(long vendedorId = 1) => new()
    {
        VendedorId = vendedorId,
        Descricao = "Venda teste",
        Valor = 100,
        DtInclusao = DateTime.Today
    };

    private static Vendedor VendedorAtivo() => new()
    {
        NomeCompleto = "Pessoa",
        DocumentoTipo = "Outro",
        DocumentoNumero = "123",
        Telefone = "123",
        Relacionamento = "Cliente",
        Situacao = "Ativo",
        Email = "pessoa@example.invalid"
    };

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }
}
