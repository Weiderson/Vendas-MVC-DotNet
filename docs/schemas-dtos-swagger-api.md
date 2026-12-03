Documentação da API (OpenAPI / Swagger)

# Schemas, Contratos (Request/Response) e DTOs

Explicação prática sobre como funcionam os modelos exibidos na seção **Schemas** do Swagger,
o papel de `ApiTokenResponse`, `ProblemDetails`, entidades de domínio e o objetivo dos DTOs na **WebApi**.

## 1. O que é `ApiTokenResponse` e por que aparece em Schemas?

`ApiTokenResponse` (em `WebApi/Contracts/ApiLoginModels.cs`) não é um endpoint da API, e sim o
**tipo de retorno (DTO de saída)** do método `Login` em
`WebApi/Controllers/v1/AuthController.cs` (`POST /api/v1/auth/login`).

Na assinatura do controller, ele aparece como `Task<ActionResult<ApiTokenResponse>>` e
`[ProducesResponseType(typeof(ApiTokenResponse), StatusCodes.Status200OK)]`.

```
{
  "access_token": "eyJhbGciOiJIUzI1NiIs...",
  "token_type": "Bearer",
  "expires_in": 900
}
```

- **`access_token`:** token JWT assinado usado no cabeçalho `Authorization: Bearer <token>`.
- **`token_type`:** tipo da autenticação (sempre `"Bearer"`).
- **`expires_in`:** validade do token em segundos (`900` = 15 minutos).

Ele aparece em **Schemas** porque o Swagger (Swashbuckle) lê todos os tipos usados na entrada
(`[FromBody]`) e na saída (`ActionResult<T>` / `[ProducesResponseType]`) dos controllers
para montar o dicionário de modelos JSON da API. O nome exibido vem de `CustomSchemaIds` em
`WebApi/Program.cs`, que usa `[DisplayName]` (quando definido) ou o nome da classe.

## 2. Por que usar sufixos `Request` e `Response`?

Os sufixos não são obrigatórios no C# nem no Swagger, mas são uma convenção para deixar explícita a direção
dos dados e evitar conflitos de nomes no mesmo fluxo:

- **`Request`:** dados que **entram** na API (ex.: `ApiLoginRequest` com e-mail e senha).
- **`Response`:** dados que **saem** da API (ex.: `ApiTokenResponse` com o token JWT).

Se preferir nomes sem esses sufixos, basta garantir que entrada e saída continuem com nomes distintos
(porque o Swagger exige nomes únicos em `CustomSchemaIds`). Também é possível mudar apenas o nome
exibido no Swagger usando o atributo `[DisplayName("...")]` na classe.

## 3. O que é `ProblemDetails`?

`ProblemDetails` não é uma classe criada manualmente no projeto — ela é nativa do
**ASP.NET Core** (`Microsoft.AspNetCore.Mvc.ProblemDetails`) e segue o padrão HTTP
**RFC 7807 / RFC 9457** para respostas de erro.

Ela aparece em **Schemas** porque `WebApi/Program.cs` registra
`AddProblemDetails()` e `UseExceptionHandler()`, e os controllers com
`[ApiController]` retornam erros padronizados (`400`, `401`, `404`,
`502`, `503`) via `Problem(...)`:

```
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.6.4",
  "title": "The authentication service is unavailable.",
  "status": 503,
  "detail": "...",
  "instance": "/api/v1/auth/login"
}
```

## 4. Entidades de Domínio vs. Contratos e ViewModels

| Grupo | Exemplos no projeto | Pasta | Por que tem ou não sufixo |
| --- | --- | --- | --- |
| **Entidades de domínio** | `Projecao`, `Venda`, `Vendedor` | `WebApi/Domain/Model/` | Representam tabelas do banco de dados e são usadas diretamente nos endpoints CRUD; não precisam de sufixo. |
| **Contratos / DTOs** | `ApiLoginRequest`, `ApiTokenResponse`, `VendedorStatusRequest` | `WebApi/Contracts/` | Não são tabelas do banco; modelam entradas e saídas pontuais de operações específicas. |
| **ViewModels** | `VendaVM`, `FotoVM` | `WebApi/Application/ViewModel/` | Usam o sufixo `VM` por combinarem ou adaptarem dados para consulta/upload. |

## 5. Objetivo Principal dos DTOs

Um **DTO** (*Data Transfer Object*) serve para separar o contrato da API das entidades do
banco de dados, transportando apenas os dados necessários para cada operação:

- **Segurança (entrada e saída):** evita *over-posting* (ex.: `VendedorStatusRequest` aceita apenas `ativo`, impedindo alterar `Id` ou `DtInclusao`) e evita expor colunas internas na resposta.
- **Desacoplamento:** permite alterar tabelas e colunas internas sem quebrar automaticamente o JSON consumido pelos clientes.
- **Formato sob medida:** possibilita combinar campos de várias tabelas (como `VendaVM`, que une `Venda` + `VendedorNome`) ou modelar fluxos sem tabela própria (como login e token).
- **Validação e documentação mais limpas:** concentra apenas as regras e anotações (`[Required]`, `[EmailAddress]`) daquela rota específica no Swagger.
