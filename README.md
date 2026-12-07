# Sistema de Projeção de Vendas

**Versão original de 2025 · ASP.NET Core MVC e .NET 9**

Esta é a primeira versão do sistema de projeção de vendas. Ela reúne um painel anual por vendedor, consultas de metas e uma API para operações de vendas e cadastro.

[Ver a versão atualizada do MVC](https://github.com/Weiderson/WebApp-WebApi-Vendas/tree/atualizacao)

## Visão geral

![Página inicial da versão original do MVC, com atalhos para Projeção e API Venda](docs/images/pagina-inicial-2025.png)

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

3. Inicie os projetos em terminais separados.

```powershell
dotnet run --project ./WebApi/WebApi.csproj --launch-profile http
dotnet run --project ./WebApp/WebApp.csproj --launch-profile http
```

Acesse [a página inicial](http://localhost:5085/) ou [o Swagger da API](http://localhost:5152/swagger).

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
