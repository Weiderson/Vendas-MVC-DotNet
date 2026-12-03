# Sistema de Projeção de Vendas

Aplicação ASP.NET Core MVC e Web API para consultar vendedores, vendas e projeções. O WebApp combina consultas ao banco de negócio compartilhado com chamadas HTTP autenticadas à API para operações de estado de vendedores e para a tela **API VENDA**.

## Funcionalidades

- Painel de vendas por vendedor com total anual, projeção, desempenho individual e gráfico em Chart.js.
- Inativação e reativação de vendedores pela interface, com atualização do DataTable sem recarregar a página.
- Consulta de vendas pela tela **API VENDA**, que obtém os dados do endpoint REST da API.
- Cadastro e edição de vendedores pela tela **API VENDEDORES**, com exclusão física e atualização sem recarregar a página.
- Cadastro, consulta, atualização e exclusão de vendedores, vendas e projeções pelos endpoints da API.
- Consulta, envio e exclusão de fotos de vendedores na API v3.
- Cadastro e login de usuários usando ASP.NET Core Identity.
- Versionamento de API e documentação interativa no Swagger.

## Como o WebApp acessa os dados

| Tela ou serviço | Forma de acesso | Banco ou endpoint |
| --- | --- | --- |
| **PROJEÇÃO** (`/VendedorApp`) | Consulta pelo `WebApp.Data.AppContext`; mudanças de estado via API | SQLite `WebApi\WebApi.db`; `PATCH /api/v1/vendedor/{id}/status` |
| **API VENDA** (`/VendaAPI`) | Requisição HTTP feita pelo WebApp | `GET /api/v1/venda` |
| **API VENDEDORES** (`/VendedorApi`) | Requisições HTTP feitas pelo WebApp | `GET`, `POST` e `PUT /api/v1/vendedor`; `DELETE /api/v2/vendedor/{id}` |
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
| Gestão de vendedores via API (**API VENDEDORES**) | <http://localhost:5085/VendedorApi> |
| Swagger da API | <http://localhost:5152/swagger> |

## Endereço da API usado pelo WebApp

O WebApp lê a URL base da API pela configuração `WebApi:BaseUrl`. Em Development, o valor local `http://localhost:5152/` está definido em `WebApp\appsettings.Development.json`.

Nos demais ambientes, configure `WebApi__BaseUrl` no serviço WebApp com a URL HTTPS pública ou interna da API. Essa configuração é obrigatória: se estiver ausente ou inválida, o WebApp interrompe a inicialização em vez de tentar acessar um endereço `localhost`. A URL deve ser absoluta e não pode conter credenciais.

`WebApi__BaseUrl` define o endereço da API que o WebApp chama. Já `WebApp__BaseUrl`, configurado no serviço WebApi mais adiante neste documento, é o endereço do WebApp usado pela API para encaminhar a autenticação.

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

Na tela **API VENDEDORES**, a lista inclui vendedores ativos e inativos. Novos vendedores são criados ativos; a edição mantém a situação atual. A exclusão é definitiva e é bloqueada para vendedores com vendas ou fotos vinculadas. Para inativar ou reativar sem apagar o histórico, utilize a tela **PROJEÇÃO**.

Na ação **Foto** de cada vendedor, é possível consultar, adicionar, trocar ou excluir a imagem. Sem foto, é exibida a imagem padrão; a inclusão e a troca exigem vendedor ativo e arquivo PNG ou JPEG de até 5 MiB. A imagem selecionada é exibida como prévia, mas só é salva após a confirmação. A troca usa `PUT /api/v3/foto/{id}`, com o ID da foto e os campos `VendedorId` e `File` em `multipart/form-data`: a imagem anterior só é substituída após a validação. A consulta `GET /api/v3/foto/{id}` usa o ID do vendedor, enquanto a exclusão `DELETE /api/v3/foto/{id}` usa o ID da foto.

Ao cadastrar ou editar um vendedor com documento do tipo CPF, a API valida os dígitos verificadores e rejeita sequências repetidas. O CPF pode ser informado com 11 dígitos ou no formato `000.000.000-00`. Os CPFs do seed são sintéticos e válidos apenas quanto ao cálculo dos dígitos; não há verificação de existência ou titularidade.
O formulário também valida o CPF antes de enviar a solicitação, enquanto a API mantém a validação para chamadas diretas.

Na aplicação web, **Inativar** e **Reativar** chamam `PATCH /api/v1/vendedor/{id}/status` com `{"ativo": false}` ou `{"ativo": true}`. A API altera somente `DtExclusao`, preservando a situação comercial e as vendas existentes. O filtro **Exibir inativos** mostra esses registros e oferece a ação **Reativar**; após qualquer mudança, o grid e os indicadores são atualizados sem recarregar a página. Os indicadores continuam considerando apenas vendedores ativos. Consulte o [guia técnico da atualização Ajax do DataTable](docs/atualizacao-datatable-inativacao-vendedor.html). A listagem da API continua incluindo vendas não excluídas associadas a vendedores inativos, preservando o histórico; a exclusão lógica de uma venda é uma operação separada.

A página **PROJEÇÃO** consulta a meta e calcula os indicadores diretamente no banco. O botão da meta abre a página **API PROJEÇÃO**, onde é possível listar, cadastrar e alterar metas anuais usando a API. As duas páginas usam o mesmo banco; para ver uma alteração no painel, atualize-o. O cadastro usa `POST /api/v1/projecao` e a alteração usa `PUT /api/v1/projecao/ano/{ano}` com `{"valor": 350000}`; a alteração exige uma meta ativa existente. A API também oferece `GET /api/v1/projecao/ano/{ano}`, que retorna `existe: false` e `valor: null` quando não há meta ativa. Uma projeção excluída para o mesmo ano não é reativada automaticamente: a API informa conflito. A exclusão de metas não está disponível na página.

Quando não há uma meta positiva para o ano selecionado, o painel informa que ela não está definida e oferece um link para gerenciá-la. O ano selecionado é preservado ao filtrar vendedores e ao inativar ou reativar um vendedor.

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

Configure o envio de e-mail de confirmação de conta e recuperação de senha no User Secrets do WebApp com `Smtp:Host`, `Smtp:Port`, `Smtp:EnableSsl`, `Smtp:FromAddress` e, quando exigido pelo provedor, `Smtp:UserName` e `Smtp:Password`. Os links usam tokens temporários do ASP.NET Core Identity. Em Development, se SMTP não estiver configurado, os links aparecem apenas nos logs locais; em outros ambientes, SMTP precisa estar configurado.

Se credenciais reais já foram versionadas, faça a rotação: removê-las dos arquivos atuais não apaga valores de commits anteriores.

Não armazene senhas ou outras credenciais em texto aberto no README ou no controle de versão. Prefira User Secrets ou variáveis de ambiente para valores sensíveis.

## Estrutura principal

- `WebApp\` — aplicação MVC, telas, Identity e acesso direto ao painel.
- `WebApi\` — API REST, controladores, modelos, SQLite e dados de demonstração.
- `RazorClassLibrary\` — componentes e recursos Razor compartilhados.

## Tecnologias

.NET 9, ASP.NET Core MVC, ASP.NET Core Identity, Entity Framework Core com SQLite, versionamento de API, Swagger, Razor Class Library e Chart.js.

## Autor

**Weiderson Mendes Queiroz — Analista Desenvolvedor .NET**

- [LinkedIn](https://www.linkedin.com/in/weiderson)
- [E-mail](mailto:weidersn@protonmail.com)
