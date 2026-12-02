# Sistema de Projeção de Vendas

Aplicação ASP.NET Core MVC e Web API para consultar vendedores, vendas e projeções. O WebApp combina consultas ao banco de negócio compartilhado com chamadas HTTP autenticadas à API para operações de estado de vendedores e para a tela **API VENDA**.

## Funcionalidades

- Painel de vendas por vendedor com total anual, projeção, desempenho individual e gráfico em Chart.js.
- Inativação e reativação de vendedores pela interface, com atualização do DataTable sem recarregar a página.
- Consulta de vendas pela tela **API VENDA**, que obtém os dados do endpoint REST da API.
- Cadastro, consulta, atualização e exclusão de vendedores, vendas e projeções pelos endpoints da API.
- Consulta, envio e exclusão de fotos de vendedores na API v3.
- Cadastro e login de usuários usando ASP.NET Core Identity.
- Versionamento de API e documentação interativa no Swagger.

## Como o WebApp acessa os dados

| Tela ou serviço | Forma de acesso | Banco ou endpoint |
| --- | --- | --- |
| **PROJEÇÃO** (`/VendedorApp`) | Consulta pelo `WebApp.Data.AppContext`; mudanças de estado via API | SQLite `WebApi\WebApi.db`; `PATCH /api/v1/vendedor/{id}/status` |
| **API VENDA** (`/VendaAPI`) | Requisição HTTP feita pelo WebApp | `GET /api/v1/venda` |
| API de vendas, vendedores, projeções e fotos | Entity Framework Core pela API | O mesmo SQLite `WebApi\WebApi.db` |
| Contas e Identity | Contexto separado do WebApp | SQLite `WebApp\WebAppUsers.db` |

Assim, **PROJEÇÃO** consulta o banco compartilhado diretamente para montar o painel e passa pela API para mudar o estado dos vendedores. **API VENDA** também passa pela API. O banco de usuários é separado.

## Executar localmente

Requisito: [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

Abra dois terminais na raiz do repositório.

**Terminal 1 — API:**

```powershell
dotnet run --project .\WebApi\WebApi.csproj --launch-profile http
```

No perfil `http`, a API escuta em `http://localhost:5152`. O WebApp usa esse endereço local para chamar a API durante o desenvolvimento.

**Terminal 2 — WebApp:**

```powershell
dotnet run --project .\WebApp\WebApp.csproj --launch-profile http
```

Endereços locais:

| Recurso | Endereço |
| --- | --- |
| Página inicial | <http://localhost:5085> |
| Painel e gráfico (**PROJEÇÃO**) | <http://localhost:5085/VendedorApp> |
| Lista de vendas via API (**API VENDA**) | <http://localhost:5085/VendaAPI> |
| Swagger da API | <http://localhost:5152/swagger> |

## Banco local e dados de demonstração

Na primeira inicialização, a API aplica as migrations SQLite e insere dados de demonstração somente se as tabelas de negócio estiverem vazias:

- 6 vendedores;
- 18 vendas;
- uma projeção para o ano atual, no valor de R$ 350.000;
- 6 fotos demonstrativas armazenadas como BLOB na tabela `Fotos`.

Em bancos já preenchidos, o seeder não substitui vendedores, vendas ou projeções; ele apenas acrescenta fotos que ainda faltam para os vendedores de demonstração reconhecidos pelo e-mail, sem sobrescrever fotos existentes. Os arquivos das imagens ficam incorporados à API, então a inicialização não depende de acesso à internet. As fontes e informações de uso estão em `WebApi\Infrastructure\SeedImages\SOURCES.txt`.

Para o banco existente, a inicialização confere o esquema criado anteriormente e registra um baseline de migration, sem apagar ou recriar tabelas. Se o esquema não corresponder ao esperado, a API para antes de aplicar alterações. O arquivo do banco de negócio é `WebApi\WebApi.db`; o banco Identity é `WebApp\WebAppUsers.db`. Ambos são locais e estão ignorados pelo Git. O WebApp também aplica migrations SQLite próprias ao banco Identity, registrando um baseline após conferir as tabelas e índices existentes. Em um clone novo, inicie a API primeiro para criar e popular o banco de negócio.

O login não possui usuário/senha padrão documentados. Cadastre uma conta pelo WebApp e confirme o endereço de e-mail antes de entrar ou solicitar um JWT. Em Development, se SMTP não estiver configurado, o link de confirmação aparece nos logs locais do WebApp.
O passo a passo detalhado está em [`docs/confirmacao-email-conta.html`](docs/confirmacao-email-conta.html).

## Endpoints da API

As rotas versionadas usam o formato `/api/v{versão}/{recurso}`.

| Versão | Rota | Operações |
| --- | --- | --- |
| v1 | `/api/v1/auth/login` | Autenticar no Identity pelo WebApp e obter JWT |
| v1 | `/api/v1/projecao` | Listar/consultar, cadastrar, atualizar e excluir logicamente projeções |
| v1 | `/api/v1/venda` | Listar/consultar, cadastrar, atualizar e excluir logicamente vendas |
| v1 | `/api/v1/vendedor` | Listar/consultar, cadastrar, atualizar e excluir logicamente vendedores; `PATCH /{id}/status` ativa ou inativa |
| v2 | `/api/v2/vendedor` | Listar/consultar vendedores e excluir fisicamente |
| v3 | `/api/v3/foto` | Listar/consultar fotos, enviar em `/Upload` e excluir foto |

Na aplicação web, **Inativar** e **Reativar** chamam `PATCH /api/v1/vendedor/{id}/status` com `{"ativo": false}` ou `{"ativo": true}`. A API altera somente `DtExclusao`, preservando a situação comercial e as vendas existentes. O filtro **Exibir inativos** mostra esses registros e oferece a ação **Reativar**; após qualquer mudança, o grid e os indicadores são atualizados sem recarregar a página. Os indicadores continuam considerando apenas vendedores ativos. Consulte o [guia técnico da atualização Ajax do DataTable](docs/atualizacao-datatable-inativacao-vendedor.html). A listagem da API continua incluindo vendas não excluídas associadas a vendedores inativos, preservando o histórico; a exclusão lógica de uma venda é uma operação separada.

Todas as operações de negócio da API exigem um JWT no cabeçalho `Authorization: Bearer`. A exceção é `POST /api/v1/auth/login`, público para autenticação: envie `email` e `password` em JSON. A API encaminha as credenciais ao WebApp, que valida o ASP.NET Core Identity e emite o JWT com validade de 15 minutos. No Swagger, use **Authorize** e informe somente o token, sem o prefixo `Bearer`. O upload aceita somente PNG/JPEG com até 5 MiB por arquivo; as imagens continuam armazenadas como BLOB no SQLite.

O Swagger apresenta as rotas e os modelos disponíveis para cada versão.

## Segredos locais

As credenciais não ficam nos arquivos versionados. Cada projeto possui um `UserSecretsId`; gere uma chave aleatória de 256 bits e configure a mesma chave nos dois projetos:

```powershell
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = New-Object byte[] 32
$rng.GetBytes($bytes)
$jwtKey = [Convert]::ToBase64String($bytes)
$rng.Dispose()
dotnet user-secrets set "Jwt:SigningKey" $jwtKey --project .\WebApi\WebApi.csproj
dotnet user-secrets set "Jwt:SigningKey" $jwtKey --project .\WebApp\WebApp.csproj
Remove-Variable jwtKey, bytes, rng
```

Em produção, defina `Jwt__SigningKey` com o mesmo valor nos dois serviços por meio do gerenciador de segredos do ambiente. Configure também `WebApp__BaseUrl` no serviço WebApi com a URL HTTPS base do WebApp. Em Development, o valor padrão é `http://localhost:5085/`. `Jwt:Issuer` e `Jwt:Audience` já têm valores não secretos nos arquivos `appsettings.json`.

Para obter um token para o Swagger, envie `POST http://localhost:5152/api/v1/auth/login` com as credenciais de uma conta cadastrada e confirmada no WebApp:

```json
{
  "email": "seu-email",
  "password": "sua-senha"
}
```

Copie o campo `access_token` da resposta e cole em **Authorize** no Swagger da API (`http://localhost:5152/swagger`). O endpoint de emissão retorna `401 Unauthorized` para credenciais inválidas.

Para usar o SQL Server externo, configure também `ConnectionStrings:ClientesDatabase` no projeto WebApi e `ConnectionStrings:VendedorConnection` e `ConnectionStrings:DefaultConnection` no WebApp via `dotnet user-secrets set`, usando os valores do seu ambiente. As conexões SQL Server foram removidas dos `appsettings.json` versionados.

Configure o envio de e-mail de confirmação de conta e recuperação de senha no User Secrets do WebApp com `Smtp:Host`, `Smtp:Port`, `Smtp:EnableSsl`, `Smtp:FromAddress` e, quando exigido pelo provedor, `Smtp:UserName` e `Smtp:Password`. Os links usam tokens temporários do ASP.NET Core Identity. Em Development, se SMTP não estiver configurado, os links aparecem apenas nos logs locais; em outros ambientes, SMTP precisa estar configurado.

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
