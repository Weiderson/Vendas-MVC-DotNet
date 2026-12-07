using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WebApp.Controllers;

[AllowAnonymous]
[Route("Demonstracao")]
public sealed class DemonstracaoController : Controller
{
    private static readonly IReadOnlyList<int> Anos = Array.AsReadOnly(new[] { 2026, 2025 });

    [HttpGet]
    public IActionResult Index(int ano = 2026)
    {
        if (!ModelState.IsValid || !Anos.Contains(ano))
            return NotFound();

        return View(new Painel(ano, Anos, CriarExemplos(ano)));
    }

    [HttpGet("Detalhes")]
    public IActionResult Detalhes(long id, int ano = 2026)
    {
        if (!ModelState.IsValid || !Anos.Contains(ano))
            return NotFound();

        var vendedor = CriarExemplos(ano).FirstOrDefault(v => v.Id == id);
        return vendedor is null ? NotFound() : View(vendedor);
    }

    // Os exemplos são fixos para que a demonstração funcione sem acessar as vendas reais.
    private static IReadOnlyList<VendedorExemplo> CriarExemplos(int ano)
    {
        var ajuste = ano == 2025 ? 0.85m : 1m;
        return
        [
            new(1, "Camila", "Interno", ano, 50_000m * ajuste, 22_800m * ajuste, 19_700m * ajuste),
            new(2, "Rafael", "Interno", ano, 50_000m * ajuste, 19_300m * ajuste, 16_200m * ajuste),
            new(3, "Júlia", "Externo", ano, 55_000m * ajuste, 26_400m * ajuste, 18_200m * ajuste)
        ];
    }

    public sealed record Painel(int Ano, IReadOnlyList<int> Anos, IReadOnlyList<VendedorExemplo> Vendedores)
    {
        public decimal Meta => Vendedores.Sum(v => v.Meta);
        public decimal Total => Vendedores.Sum(v => v.Total);
    }

    public sealed record VendedorExemplo(long Id, string Nome, string Grupo, int Ano, decimal Meta, decimal Marco, decimal Julho)
    {
        public decimal Total => Marco + Julho;
    }
}
