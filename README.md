# Sistema de Projeção de Vendas

**Versão original de 2025 · ASP.NET Core MVC e .NET 9**

Esta é a primeira versão do sistema de projeção de vendas. Ela reúne um painel anual por vendedor, consultas de metas e uma API para operações de vendas e cadastro.

O suporte ao .NET 9 terminou em 10 de novembro de 2026. Esta versão fica como registro histórico do projeto. [Política de suporte do .NET](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

[Ver a versão atualizada do MVC](https://github.com/Weiderson/WebApp-WebApi-Vendas/tree/atualizacao)

## Visão geral

![Painel de projeção da versão original do MVC, com gráfico de vendas, meta anual e resultados por vendedor](docs/images/painel-projecao-2025.png)

*Captura do painel original com dados fictícios.*

Para reproduzir o painel, cadastre uma meta para o ano atual, vendedores e vendas de exemplo.

## O que você pode fazer

- Consultar a projeção de vendas e detalhar os vendedores pelo painel.
- Gerenciar projeções, vendas e vendedores pela API.
- Gerenciar fotos de vendedores pela API v3.

## Executar localmente

Use o **SDK .NET 9** e uma instância do **SQL Server**. Para aplicar as migrações pelo terminal, instale também o **dotnet-ef 9**.

1. Configure as conexões dos bancos de contas e de vendas. No `WebApp`, as chaves são `DefaultConnection` e `VendedorConnection`. No `WebApi`, configure `ClientesDatabase` para apontar para o mesmo banco de vendas.
2. Aplique as migrações a partir da raiz do projeto. Os scripts SQL originais também estão em [SqlScripts](SqlScripts).

```powershell
dotnet ef database update --project ./WebApp/WebApp.csproj --context UserContext
dotnet ef database update --project ./WebApi/WebApi.csproj --context Context
```

3. Se o certificado HTTPS de desenvolvimento ainda não for confiável, execute `dotnet dev-certs https --trust`. Inicie a API com o perfil `https`, pois o WebApp original usa a porta `7141` para acessá-la. Inicie o WebApp em outro terminal.

```powershell
dotnet run --project ./WebApi/WebApi.csproj --launch-profile https
dotnet run --project ./WebApp/WebApp.csproj --launch-profile http
```

Acesse [a página inicial](http://localhost:5085/) ou [o Swagger da API](https://localhost:7141/swagger).

## Arquitetura

| Parte | Responsabilidade |
| --- | --- |
| `WebApp/` | Interface MVC, autenticação com ASP.NET Core Identity e painel de vendas. |
| `WebApi/` | API REST versionada e operações de negócio com Entity Framework Core. |
| `RazorClassLibrary/` | Componentes Razor compartilhados. |

O SQL Server armazena as contas e os dados de vendas em bancos separados. A API v1 usa exclusão lógica em projeções, vendas e vendedores. A v2 inclui a exclusão física de vendedores, e a v3 trata de fotos.

## Autor

**Weiderson Mendes Queiroz - Analista Desenvolvedor .NET**

- [LinkedIn](https://www.linkedin.com/in/weiderson)
- [E-mail](mailto:weidersn@protonmail.com)
