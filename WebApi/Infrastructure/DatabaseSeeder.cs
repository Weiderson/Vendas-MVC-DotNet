using WebApi.Domain.Model;
using WebApi.infrastructure;

namespace WebApi.Infrastructure;

public static class DatabaseSeeder
{
    public static void Seed(Context context)
    {
        if (context.Vendedores.Any()
            || context.Vendas.Any()
            || context.Fotos.Any()
            || context.Projecoes.Any())
        {
            return;
        }

        using var transaction = context.Database.BeginTransaction();

        var vendedores = new[]
        {
            new Vendedor
            {
                NomeCompleto = "Ana Costa",
                DocumentoTipo = "CPF",
                DocumentoNumero = "00000000001",
                Telefone = "11999990001",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "ana.costa@example.com"
            },
            new Vendedor
            {
                NomeCompleto = "Bruno Lima",
                DocumentoTipo = "CPF",
                DocumentoNumero = "00000000002",
                Telefone = "11999990002",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "bruno.lima@example.com"
            },
            new Vendedor
            {
                NomeCompleto = "Carla Mendes",
                DocumentoTipo = "CPF",
                DocumentoNumero = "00000000003",
                Telefone = "11999990003",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "carla.mendes@example.com"
            },
            new Vendedor
            {
                NomeCompleto = "Diego Alves",
                DocumentoTipo = "CPF",
                DocumentoNumero = "00000000004",
                Telefone = "11999990004",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "diego.alves@example.com"
            }
        };

        context.Vendedores.AddRange(vendedores);
        context.SaveChanges();

        if (vendedores.Any(vendedor => vendedor.Id is null))
        {
            throw new InvalidOperationException("Não foi possível gerar os IDs dos vendedores de demonstração.");
        }

        var ano = DateTime.Today.Year;
        var vendas = new[]
        {
            new Venda { VendedorId = vendedores[0].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 25000m, DtInclusao = new DateTime(ano, 1, 15) },
            new Venda { VendedorId = vendedores[0].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 22000m, DtInclusao = new DateTime(ano, 4, 15) },
            new Venda { VendedorId = vendedores[0].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 30000m, DtInclusao = new DateTime(ano, 8, 15) },
            new Venda { VendedorId = vendedores[1].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 18000m, DtInclusao = new DateTime(ano, 1, 20) },
            new Venda { VendedorId = vendedores[1].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 24000m, DtInclusao = new DateTime(ano, 4, 20) },
            new Venda { VendedorId = vendedores[1].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 20000m, DtInclusao = new DateTime(ano, 8, 20) },
            new Venda { VendedorId = vendedores[2].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 32000m, DtInclusao = new DateTime(ano, 1, 25) },
            new Venda { VendedorId = vendedores[2].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 35000m, DtInclusao = new DateTime(ano, 4, 25) },
            new Venda { VendedorId = vendedores[2].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 28000m, DtInclusao = new DateTime(ano, 8, 25) },
            new Venda { VendedorId = vendedores[3].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 15000m, DtInclusao = new DateTime(ano, 1, 10) },
            new Venda { VendedorId = vendedores[3].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 18000m, DtInclusao = new DateTime(ano, 4, 10) },
            new Venda { VendedorId = vendedores[3].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 22000m, DtInclusao = new DateTime(ano, 8, 10) }
        };

        context.Vendas.AddRange(vendas);
        context.Projecoes.Add(new Projecao
        {
            Ano = ano.ToString(),
            Valor = 350000,
            DtInclusao = DateTime.Now
        });

        context.SaveChanges();
        transaction.Commit();
    }
}
