# Sistema de Projecao de Vendas

Aplicacao ASP.NET Core MVC e Web API para consultar e gerenciar vendedores, vendas, metas e fotos, com painel anual e autenticacao por perfis.

## Funcionalidades

- Painel anual por vendedor com metas, vendas e graficos.
- Cadastro e gestao de vendedores, vendas, metas e fotos.
- Inativacao e reativacao de vendedores sem excluir o historico.
- Identity com perfis Consulta e Administrador.
- API REST versionada com autenticacao JWT e Swagger em Development.

## Arquitetura

- `WebApp`: aplicacao MVC, ASP.NET Core Identity e acesso ao painel.
- `WebApi`: API REST, regras de negocio e dados de demonstracao.
- `WebAppUsers.db`: contas, senhas, perfis e sessoes.
- `WebApi.db`: vendedores, vendas, metas e fotos.

O painel consulta diretamente `WebApi.db` em algumas telas. As operacoes de alteracao sao feitas pela API sobre o mesmo banco de negocio.

## Requisitos

- .NET 9 SDK.
- PowerShell no Windows.
- Chave JWT Base64 compartilhada pelos projetos.

## Executar localmente

Configure a chave JWT conforme [Segredos](#segredos-e-producao).

**Terminal 1 - API:**

```powershell
dotnet run --project .\WebApi\WebApi.csproj --launch-profile http
```

**Terminal 2 - WebApp:**

```powershell
dotnet run --project .\WebApp\WebApp.csproj --launch-profile http
```

| Recurso | Endereco |
| --- | --- |
| Pagina inicial | http://localhost:5085 |
| Painel | http://localhost:5085/VendedorApp |
| API Venda | http://localhost:5085/VendaApi |
| API Vendedores | http://localhost:5085/VendedorApi |
| API Projecao | http://localhost:5085/ProjecaoApi |
| Swagger | http://localhost:5152/swagger |

## Dados de demonstracao

O seed cria, em banco vazio:

- 6 vendedores.
- 60 vendas: 5 vendas por vendedor em 2025 e 5 em 2026.
- Meta de R$ 4.000.000 em 2025.
- Meta de R$ 4.300.000 em 2026.
- 6 fotos de demonstracao.

Dados existentes nao sao substituidos pela inicializacao.

## Perfis

- **Consulta:** pode listar e consultar dados.
- **Administrador:** pode cadastrar, alterar e excluir registros e gerenciar perfis.

Novas contas recebem o perfil Consulta. O primeiro administrador e configurado depois do cadastro e confirmacao do e-mail:

```powershell
dotnet run --project .\WebApp\WebApp.csproj -- --configurar-administrador
```

O sistema protege o ultimo administrador contra rebaixamento.

## Segredos e producao

Cada projeto possui um `UserSecretsId`. Gere uma chave de 256 bits e configure o mesmo valor nos dois projetos:

```powershell
$bytes = New-Object byte[] 32
[Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
$jwtKey = [Convert]::ToBase64String($bytes)
dotnet user-secrets set "Jwt:SigningKey" $jwtKey --project .\WebApi\WebApi.csproj
dotnet user-secrets set "Jwt:SigningKey" $jwtKey --project .\WebApp\WebApp.csproj
Remove-Variable jwtKey, bytes
```

Em producao:

- Use HTTPS e configure `WebApi__BaseUrl` e `WebApp__BaseUrl`.
- Configure `Cors__AllowedOrigins__0` com a origem HTTPS do WebApp.
- Configure o JWT com um gerenciador de segredos.
- Configure proxies confiaveis somente em `Proxy:KnownProxies`.
- Nao habilite Swagger fora de Development.
- Nao exponha publicamente `/metrics`.

Consulte `WebApi/appsettings.Production.json` antes da implantacao.

## Testes

Os testes oficiais usam xUnit e cobrem regras unitarias e cenarios integrados com bancos e servidores temporarios.

```powershell
dotnet restore .\WebApp\WebApp.csproj
dotnet restore .\WebApi\WebApi.csproj
dotnet test .\tests\Vendas.IntegrationTests\Vendas.IntegrationTests.csproj
```

## Documentacao

- [Auditoria completa da API](docs/auditoria-completa-api.html)

## Estrutura principal

- `WebApp/` - MVC, Identity e painel.
- `WebApi/` - API REST, modelos, migrations e seed.
- `RazorClassLibrary/` - componentes Razor compartilhados.
- `tests/Vendas.IntegrationTests/` - testes xUnit.

## Tecnologias

1. .NET 9
2. ASP.NET Core MVC
3. ASP.NET Core Identity
4. Entity Framework Core
5. SQLite
6. JWT
7. Swagger
8. Razor Class Library
9. Chart.js

## Autor

**Weiderson Mendes Queiroz - Analista Desenvolvedor .NET**

- [LinkedIn](https://www.linkedin.com/in/weiderson)
- [E-mail](mailto:weidersn@protonmail.com)
