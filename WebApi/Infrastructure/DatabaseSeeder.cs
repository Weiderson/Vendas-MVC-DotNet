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
            SeedMissingDemoPhotos(context);
            context.SaveChanges();
            return;
        }

        using var transaction = context.Database.BeginTransaction();

        var vendedores = new[]
        {
            new Vendedor
            {
                NomeCompleto = "Ana Costa",
                DocumentoTipo = "CPF",
                DocumentoNumero = "11266798528",
                Telefone = "11999990001",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "ana.costa@example.com",
                DtInclusao = new DateTime(DateTime.Today.Year, 1, 1)
            },
            new Vendedor
            {
                NomeCompleto = "Bruno Lima",
                DocumentoTipo = "CPF",
                DocumentoNumero = "44304640143",
                Telefone = "11999990002",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "bruno.lima@example.com"
            },
            new Vendedor
            {
                NomeCompleto = "Carla Mendes",
                DocumentoTipo = "CPF",
                DocumentoNumero = "63286277002",
                Telefone = "11999990003",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "carla.mendes@example.com"
            },
            new Vendedor
            {
                NomeCompleto = "Diego Alves",
                DocumentoTipo = "CPF",
                DocumentoNumero = "67151452454",
                Telefone = "11999990004",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "diego.alves@example.com"
            },
            new Vendedor
            {
                NomeCompleto = "João Pereira",
                DocumentoTipo = "CPF",
                DocumentoNumero = "84405537224",
                Telefone = "11999990005",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "joao.pereira@example.com"
            },
            new Vendedor
            {
                NomeCompleto = "Mariana Souza",
                DocumentoTipo = "CPF",
                DocumentoNumero = "93750083711",
                Telefone = "11999990006",
                Relacionamento = "Cliente",
                Situacao = "Ativo",
                Email = "mariana.souza@example.com"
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
            new Venda { VendedorId = vendedores[1].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 14000m, DtInclusao = new DateTime(ano, 4, 20) },
            new Venda { VendedorId = vendedores[1].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 20000m, DtInclusao = new DateTime(ano, 8, 20) },
            new Venda { VendedorId = vendedores[2].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 32000m, DtInclusao = new DateTime(ano, 1, 25) },
            new Venda { VendedorId = vendedores[2].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 35000m, DtInclusao = new DateTime(ano, 4, 25) },
            new Venda { VendedorId = vendedores[2].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 28000m, DtInclusao = new DateTime(ano, 8, 25) },
            new Venda { VendedorId = vendedores[3].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 15000m, DtInclusao = new DateTime(ano, 1, 10) },
            new Venda { VendedorId = vendedores[3].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 18000m, DtInclusao = new DateTime(ano, 4, 10) },
            new Venda { VendedorId = vendedores[3].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 22000m, DtInclusao = new DateTime(ano, 8, 10) },
            new Venda { VendedorId = vendedores[4].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 16000m, DtInclusao = new DateTime(ano, 1, 5) },
            new Venda { VendedorId = vendedores[4].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 16000m, DtInclusao = new DateTime(ano, 4, 5) },
            new Venda { VendedorId = vendedores[4].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 16000m, DtInclusao = new DateTime(ano, 8, 5) },
            new Venda { VendedorId = vendedores[5].Id!.Value, Descricao = "Venda de demonstração - janeiro", Valor = 27000m, DtInclusao = new DateTime(ano, 1, 8) },
            new Venda { VendedorId = vendedores[5].Id!.Value, Descricao = "Venda de demonstração - abril", Valor = 19000m, DtInclusao = new DateTime(ano, 4, 8) },
            new Venda { VendedorId = vendedores[5].Id!.Value, Descricao = "Venda de demonstração - agosto", Valor = 32000m, DtInclusao = new DateTime(ano, 8, 8) }
        };

        context.Vendas.AddRange(vendas);
        context.Projecoes.Add(new Projecao
        {
            Ano = ano.ToString(),
            Valor = 350000,
            DtInclusao = DateTime.UtcNow
        });

        SeedMissingDemoPhotos(context);
        context.SaveChanges();
        transaction.Commit();
    }

    private static void SeedMissingDemoPhotos(Context context)
    {
        var photoSeeds = new (string Email, string FileName)[]
        {
            ("ana.costa@example.com", "ana-costa.jpg"),
            ("bruno.lima@example.com", "bruno-lima.jpg"),
            ("carla.mendes@example.com", "carla-mendes.jpg"),
            ("diego.alves@example.com", "diego-alves.jpg"),
            ("joao.pereira@example.com", "joao-pereira.jpg"),
            ("mariana.souza@example.com", "mariana-souza.jpg")
        };
        var assembly = typeof(DatabaseSeeder).Assembly;

        foreach (var (email, fileName) in photoSeeds)
        {
            var vendedor = context.Vendedores.FirstOrDefault(v => v.Email == email);
            if (vendedor?.Id is not long vendedorId
                || context.Fotos.Any(f => f.VendedorId == vendedorId))
            {
                continue;
            }

            var resourceName = $"WebApi.Infrastructure.SeedImages.{fileName}";
            using var imageStream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Seed image '{resourceName}' was not found.");
            using var imageBuffer = new MemoryStream();
            imageStream.CopyTo(imageBuffer);

            context.Fotos.Add(new Foto
            {
                VendedorId = vendedorId,
                NomeArquivo = fileName,
                TipoArquivo = "image/jpeg",
                ConteudoArquivo = imageBuffer.ToArray()
            });
        }
    }
}
