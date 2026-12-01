# Sistema de Projeção de Vendas

Aplicação ASP.NET Core MVC e Web API para consultar vendedores, vendas e projeções. O WebApp oferece dois caminhos para os dados de negócio: consulta direta ao banco para o painel **PROJEÇÃO** e consumo HTTP da API para a tela **API VENDA**.

## Funcionalidades

- Painel de vendas por vendedor com total anual, projeção, desempenho individual e gráfico em Chart.js.
- Consulta de vendas pela tela **API VENDA**, que obtém os dados do endpoint REST da API.
- Cadastro, consulta, atualização e exclusão de vendedores, vendas e projeções pelos endpoints da API.
- Consulta, envio e exclusão de fotos de vendedores na API v3.
- Cadastro e login de usuários usando ASP.NET Core Identity.
- Versionamento de API e documentação interativa no Swagger.

## Como o WebApp acessa os dados

| Tela ou serviço | Forma de acesso | Banco ou endpoint |
| --- | --- | --- |
| **PROJEÇÃO** (`/VendedorApp`) | Acesso direto pelo `WebApp.Data.AppContext` | SQLite `WebApi\WebApi.db` |
| **API VENDA** (`/VendaAPI`) | Requisição HTTP feita pelo WebApp | `GET /api/v1/venda` |
| API de vendas, vendedores, projeções e fotos | Entity Framework Core pela API | O mesmo SQLite `WebApi\WebApi.db` |
| Contas e Identity | Contexto separado do WebApp | SQLite `WebApp\WebAppUsers.db` |

Assim, **PROJEÇÃO** consulta o banco diretamente, enquanto **API VENDA** passa pela API. A API e o painel usam o mesmo banco local de negócio; o banco de usuários é separado.

## Executar localmente

Requisito: [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

Abra dois terminais na raiz do repositório.

**Terminal 1 — API:**

```powershell
dotnet run --project .\WebApi\WebApi.csproj --launch-profile https
```

No perfil `https`, a API escuta em `https://localhost:7141` e `http://localhost:5152`. O WebApp usa o endereço HTTP local para chamar a API durante o desenvolvimento, evitando depender da confiança do certificado HTTPS de desenvolvimento.

**Terminal 2 — WebApp:**

```powershell
dotnet run --project .\WebApp\WebApp.csproj --launch-profile https
```

Endereços locais:

| Recurso | Endereço |
| --- | --- |
| Página inicial | <https://localhost:7209> |
| Painel e gráfico (**PROJEÇÃO**) | <https://localhost:7209/VendedorApp> |
| Lista de vendas via API (**API VENDA**) | <https://localhost:7209/VendaAPI> |
| Swagger da API | <https://localhost:7141/swagger> |
| Swagger por HTTP local | <http://localhost:5152/swagger> |

Se o navegador avisar que o certificado HTTPS de desenvolvimento não é confiável, use o endereço HTTP do Swagger ou confie no certificado de desenvolvimento local.

## Banco local e dados de demonstração

Na primeira inicialização, a API aplica as migrations SQLite e insere dados de demonstração somente se as tabelas de negócio estiverem vazias:

- 4 vendedores;
- 12 vendas;
- uma projeção para o ano atual, no valor de R$ 350.000.

O seeder não substitui nem mistura dados se já houver registros nas tabelas de negócio. Para o banco existente, a inicialização confere o esquema criado anteriormente e registra um baseline de migration, sem apagar ou recriar tabelas. Se o esquema não corresponder ao esperado, a API para antes de aplicar alterações. O arquivo do banco de negócio é `WebApi\WebApi.db`; o banco Identity é `WebApp\WebAppUsers.db`. Ambos são locais e estão ignorados pelo Git. O WebApp também aplica migrations SQLite próprias ao banco Identity, registrando um baseline após conferir as tabelas e índices existentes. Em um clone novo, inicie a API primeiro para criar e popular o banco de negócio.

O login não possui usuário/senha padrão documentados. Use o fluxo de cadastro do WebApp para criar uma conta local.

## Endpoints da API

As rotas versionadas usam o formato `/api/v{versão}/{recurso}`.

| Versão | Rota | Operações |
| --- | --- | --- |
| v1 | `/api/v1/projecao` | Listar/consultar, cadastrar, atualizar e excluir logicamente projeções |
| v1 | `/api/v1/venda` | Listar/consultar, cadastrar, atualizar e excluir logicamente vendas |
| v1 | `/api/v1/vendedor` | Listar/consultar, cadastrar, atualizar e excluir logicamente vendedores |
| v2 | `/api/v2/vendedor` | Listar/consultar vendedores e excluir fisicamente |
| v3 | `/api/v3/foto` | Listar/consultar fotos, enviar em `/Upload` e excluir foto |

As operações `POST`, `PUT` e `DELETE` exigem a chave enviada no cabeçalho `X-API-Key`; as consultas `GET` continuam públicas. O Swagger oferece o botão **Authorize** para informar a chave. O upload aceita somente PNG/JPEG com até 5 MiB por arquivo; as imagens continuam armazenadas como BLOB no SQLite.

O Swagger apresenta as rotas e os modelos disponíveis para cada versão.

## Segredos locais

As credenciais não ficam nos arquivos versionados. Cada projeto possui um `UserSecretsId`; configure uma chave aleatória igual nos dois projetos:

```powershell
dotnet user-secrets set "ApiSecurity:Key" "<chave-aleatoria>" --project .\WebApi\WebApi.csproj
dotnet user-secrets set "ApiSecurity:Key" "<mesma-chave-aleatoria>" --project .\WebApp\WebApp.csproj
```

Para consultar a chave local necessária no botão **Authorize** do Swagger, execute `dotnet user-secrets list --project .\WebApi\WebApi.csproj` e trate a saída como segredo.

Para usar o SQL Server externo, configure também `ConnectionStrings:ClientesDatabase` no projeto WebApi e `ConnectionStrings:VendedorConnection` e `ConnectionStrings:DefaultConnection` no WebApp via `dotnet user-secrets set`, usando os valores do seu ambiente. As conexões SQL Server foram removidas dos `appsettings.json` versionados.

Configure o envio de e-mail de recuperação no User Secrets do WebApp com `Smtp:Host`, `Smtp:Port`, `Smtp:EnableSsl`, `Smtp:FromAddress` e, quando exigido pelo provedor, `Smtp:UserName` e `Smtp:Password`. A recuperação de senha usa token temporário do ASP.NET Core Identity. Em Development, se SMTP não estiver configurado, o link é escrito apenas nos logs locais; em outros ambientes, SMTP precisa estar configurado.

Se as credenciais SQL anteriores eram reais, faça a rotação: removê-las dos arquivos atuais não apaga valores de commits anteriores.

## SQL Server externo

O modo local usa SQLite. As conexões SQL Server podem ser configuradas localmente com User Secrets:

- API: `ConnectionStrings:ClientesDatabase` no User Secrets de `WebApi`;
- dados de negócio do WebApp: `ConnectionStrings:VendedorConnection` no User Secrets de `WebApp`;
- Identity do WebApp: `ConnectionStrings:DefaultConnection` no User Secrets de `WebApp`.

Para voltar ao SQL Server, configure as strings de conexão adequadas e altere os registros de banco em `WebApi\Program.cs` e `WebApp\Program.cs`, ativando `UseSqlServer` e desativando o registro SQLite correspondente. As migrations SQLite do contexto local e os scripts de `SqlScripts\` para SQL Server são separados. Os scripts SQL Server não devem ser executados no SQLite; a troca de provedor não copia os dados automaticamente.

Não armazene senhas ou outras credenciais em texto aberto no README ou no controle de versão. Prefira User Secrets ou variáveis de ambiente para valores sensíveis.

## Estrutura principal

- `WebApp\` — aplicação MVC, telas, Identity e acesso direto ao painel.
- `WebApi\` — API REST, controladores, modelos, SQLite e dados de demonstração.
- `RazorClassLibrary\` — componentes e recursos Razor compartilhados.
- `SqlScripts\` — scripts de criação/manutenção para SQL Server.

## Tecnologias

.NET 9, ASP.NET Core MVC, ASP.NET Core Identity, Entity Framework Core, SQLite para execução local, SQL Server como opção externa, versionamento de API, Swagger, Razor Class Library e Chart.js.

## Autor

**Weiderson Mendes Queiroz — Analista Desenvolvedor .NET**

- [LinkedIn](https://www.linkedin.com/in/weiderson)
- [E-mail](mailto:weidersn@protonmail.com)
