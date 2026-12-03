Auditoria de Segurança e Arquitetura

# Relatório de Auditoria de CORS

Análise da política de compartilhamento de recursos entre origens (CORS) entre o frontend
**WebApp** (ASP.NET Core MVC) e a **WebApi** (ASP.NET Core Web API).

Status: Seguro e funcional (CORS desnecessário na arquitetura atual)

## Veredito Executivo

Não há configuração de CORS na `WebApi` (não existem chamadas a `AddCors` ou
`UseCors` em `WebApi/Program.cs`). Isso está **correto e seguro**
para a arquitetura atual porque o projeto utiliza o padrão **Proxy / BFF (Backend for Frontend)**:
o navegador se comunica exclusivamente com o `WebApp` na mesma origem, e quem consome a
`WebApi` é o servidor do `WebApp` via `HttpClient`.

## 1. Ambiente, Domínios e Credenciais

| Camada | URLs configuradas | Tipo de comunicação | Credenciais / Autenticação |
| --- | --- | --- | --- |
| **Frontend (`WebApp`)** | `http://localhost:5085` (HTTP)  `https://localhost:7209` (HTTPS) | Navegador ↔ `WebApp` (**Mesma origem**) | **Sim:** Cookies do ASP.NET Core Identity + `RequestVerificationToken` |
| **API (`WebApi`)** | `http://localhost:5152` (HTTP)  `https://localhost:7141` (HTTPS) | `WebApp` (servidor) ↔ `WebApi` (**Server-to-Server**) | **Sim:** Cabeçalho `Authorization: Bearer <JWT>` (sem cookies) |

- Em `WebApp/appsettings.Development.json`, a API é apontada via `"WebApi:BaseUrl": "http://localhost:5152/"`.
- Em `WebApi/appsettings.json`, `"WebApp:BaseUrl": "http://localhost:5085/"` é usada pelo `HttpClient("WebAppIdentity")` para validar credenciais no `WebApp`, e não para CORS.

## 2. Fluxo Real das Requisições

1. **1. Navegador → WebApp**
   Views Razor chamam `$.ajax(...)` para URLs relativas geradas por `@Url.Action(...)` na mesma origem.
2. **2. WebApp (Controllers/Services)**
   Controllers autenticados por cookie delegam para serviços como `VendedorApiService`, `VendaApiService` e `ProjecaoApiService`.
3. **3. WebApp → WebApi**
   O servidor envia requisições HTTP com `Authorization: Bearer <JWT>`. Chamadas server-to-server não passam por CORS.

## 3. Configuração Atual no Backend (`WebApi/Program.cs`)

O pipeline atual não registra serviços nem middleware de CORS, bloqueando por padrão qualquer requisição
cross-origin vinda de navegadores externos:

```
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseExceptionHandler();

app.MapControllers();
```

## 4. Requisições no Frontend (Razor Views + jQuery)

Todas as chamadas assíncronas em `VendaApi/Index.cshtml`, `VendedorApi/Index.cshtml`,
`ProjecaoApi/Index.cshtml` e `VendedorApp/Index.cshtml` permanecem na mesma origem:

```
$.ajax({
    url: editing ? '@Url.Action("Editar", "ProjecaoApi")' : '@Url.Action("Criar", "ProjecaoApi")',
    method: editing ? 'PUT' : 'POST',
    // Envia cookie de sessão da mesma origem + token antifalsificação
});
```

## 5. Avaliação de Segurança, Preflight (`OPTIONS`) e Credenciais

### Pontos positivos atuais

- **Menor privilégio por padrão:** Sem `UseCors`, navegadores impedem que sites terceiros consumam a `WebApi` em nome de usuários.
- **Ausência de políticas permissivas:** Não há `AllowAnyOrigin()`, `SetIsOriginAllowed(_ => true)` nem combinações inválidas com `AllowCredentials()`.
- **Proteção do JWT:** O token Bearer trafega apenas no servidor do `WebApp`, sem ficar exposto em `localStorage` ou `sessionStorage`.
- **HTTPS obrigatório fora de `Development`:** Tanto `WebApp/Program.cs` quanto `WebApi/Program.cs` validam HTTPS para URLs entre serviços em produção.

### Falhas potenciais se a `WebApi` passar a ser chamada direto do navegador

- **Bloqueio imediato:** Chamadas cross-origin (`http://localhost:5085` → `http://localhost:5152`) serão bloqueadas pelo navegador enquanto não houver política CORS.
- **Preflight (`OPTIONS`) rejeitado com 401:** Chamadas com `Authorization: Bearer`, `Content-Type: application/json`, `PUT`, `PATCH` ou `DELETE` disparam `OPTIONS` sem token. Se `app.UseCors(...)` for registrado após `app.UseAuthentication()`/`app.UseAuthorization()`, o preflight falhará com `401 Unauthorized`.
- **`AllowCredentials()` desnecessário:** Como a API autentica por Bearer token (sem cookies), não se deve habilitar `AllowCredentials()`.
- **Barra final na origem (`Origin`):** `WebApp:BaseUrl` termina com `/` (`http://localhost:5085/`), mas o cabeçalho `Origin` enviado pelo navegador não tem barra final. Passar a URL com `/` em `WithOrigins(...)` faz a política falhar.

## 6. Recomendações

- **Cenário atual (recomendado manter):** Não adicionar CORS na `WebApi` enquanto o `WebApp` continuar atuando como proxy/BFF.
- **Caso um frontend no navegador (ex.: SPA) precise chamar a `WebApi` diretamente no futuro:**
  1. Registrar origem exata sem barra final usando `webAppBaseUri.GetLeftPart(UriPartial.Authority)` e restringir métodos e cabeçalhos necessários.
  2. Posicionar `app.UseCors("FrontendPolicy")` **antes** de `app.UseAuthentication()` e `app.UseAuthorization()` em `WebApi/Program.cs`.
  3. Não habilitar `AllowCredentials()` se a autenticação continuar exclusivamente via Bearer token.

```
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(webAppBaseUri.GetLeftPart(UriPartial.Authority))
              .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
              .WithHeaders("Authorization", "Content-Type");
    });
});

// No pipeline, antes de UseAuthentication / UseAuthorization:
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
```

## 7. Comparativo: Cookies, Sessões ou Cabeçalho `Authorization`

A arquitetura atual já combina **Cookies** (no navegador ↔ `WebApp`) com
**cabeçalho `Authorization: Bearer <JWT>`** (entre `WebApp` ↔ `WebApi`),
sem utilizar sessões de servidor (`ISession`).

| Mecanismo | Uso no projeto | Avaliação | Motivo |
| --- | --- | --- | --- |
| **Cookies (Identity)** | Navegador ↔ `WebApp` | **Manter** | Opera na mesma origem com cookie `HttpOnly` e `[ValidateAntiForgeryToken]`, protegendo contra XSS sem expor tokens no JavaScript. |
| **`Authorization: Bearer` (JWT)** | `WebApp` (servidor) ↔ `WebApi` | **Manter** | Mantém a `WebApi` *stateless* (compatível com Swagger e clientes externos) e evita guardar JWT no `localStorage`/`sessionStorage`. |
| **Sessões (`ISession`)** | Não utilizado | **Não adotar** | Exigiria gerenciar expiração paralela ao Identity e cache distribuído (ex.: Redis) em múltiplas instâncias, sem ganho prático sobre o modelo atual. |
