namespace Vendas.IntegrationTests;

internal sealed class NavegadorFactAttribute : FactAttribute
{
    public NavegadorFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VENDAS_NAVEGADOR")))
            Skip = "Defina VENDAS_NAVEGADOR com o executável do Chrome ou Edge para executar este cenário.";
    }
}
