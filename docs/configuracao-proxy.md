Arquitetura e Rede

# Configuração de Proxy da Aplicação

Documentação de como o **WebApp** e a **WebApi** tratam o encaminhamento de
requisições (padrão Proxy/BFF via `HttpClient`) e cabeçalhos de proxy reverso (`ForwardedHeaders`).

## Visão Geral

O sistema não utiliza um proxy reverso HTTP transparente (como YARP ou Nginx) para repassar rotas diretamente
do navegador à API. Em vez disso, o proxy está organizado em **duas camadas complementares**:

- **Proxy de Aplicação (BFF / Server-to-Server):** o `WebApp` recebe as requisições do navegador por cookie e as encaminha à `WebApi` usando `HttpClient` com token JWT.
- **Proxy Reverso de Infraestrutura (`ForwardedHeaders`):** o `WebApp` lê `X-Forwarded-For` e `X-Forwarded-Proto` quando hospedado atrás de um balanceador ou proxy externo.

## 1. Proxy de Aplicação (BFF): `WebApp` → `WebApi`

Em `WebApp/Program.cs`, a URL base da API é lida da chave `WebApi:BaseUrl`, validada
(exigindo HTTPS fora de `Development` e proibindo credenciais embutidas na URL) e registrada em um
`HttpClient` nomeado:

```
var webApiClientSettings = new WebApiClientSettings(webApiBaseUri);
builder.Services.AddSingleton(webApiClientSettings);
builder.Services.AddHttpClient(WebApiClientSettings.ClientName, client =>
{
    client.BaseAddress = webApiClientSettings.BaseAddress;
});
```

1. **1. Navegador → WebApp**
   As views chamam rotas do próprio `WebApp` (`/VendaApi`, `/VendedorApi`, `/ProjecaoApi`, `/VendedorApp`) autenticadas por cookie do Identity.
2. **2. Emissão de JWT**
   Os serviços do `WebApp` (`VendaApiService`, `VendedorApiService`, `ProjecaoApiService`) identificam o usuário logado e geram um JWT de 15 minutos via `JwtTokenService`.
3. **3. WebApp → WebApi**
   O `HttpClient` envia a requisição para `WebApi:BaseUrl` (ex.: `http://localhost:5152/`) com o cabeçalho `Authorization: Bearer <JWT>`.

## 2. Chamada Reversa de Identidade: `WebApi` → `WebApp`

Em `WebApi/Program.cs`, a API também registra um cliente HTTP apontando para `WebApp:BaseUrl`
(`http://localhost:5085/` em `WebApi/appsettings.json`) para validar credenciais de login diretamente
no Identity do `WebApp`:

```
builder.Services.AddHttpClient("WebAppIdentity", client =>
{
    client.BaseAddress = webAppBaseUri;
    client.Timeout = TimeSpan.FromSeconds(15);
});
```

## 3. Proxy Reverso (`ForwardedHeaders`)

O `WebApp/Program.cs` configura o middleware `UseForwardedHeaders` antes do roteamento e da autenticação:

```
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
    ForwardLimit = 1
});
```

| Configuração | Comportamento atual |
| --- | --- |
| `X-Forwarded-For` | Preserva o IP original do cliente quando há 1 proxy reverso à frente do `WebApp`. |
| `X-Forwarded-Proto` | Permite identificar corretamente se a requisição externa chegou via `https` ou `http`. |
| `ForwardLimit = 1` | Aceita apenas 1 salto de proxy, evitando falsificação de cabeçalhos em cadeias mais longas. |
| `KnownProxies` / `KnownNetworks` | Mantém o padrão do ASP.NET Core (confia apenas em loopback local até que IPs de proxy sejam configurados). |

## 4. Pontos de Atenção em Produção

- **Proxy reverso externo na frente do `WebApp`:** se o proxy (Nginx, IIS, Cloud/Container) não estiver em `localhost`, será necessário informar `KnownProxies` ou `KnownNetworks` em `ForwardedHeadersOptions`, senão os cabeçalhos encaminhados serão ignorados.
- **`WebApi` atrás de proxy reverso:** atualmente `WebApi/Program.cs` não chama `UseForwardedHeaders`. Se a `WebApi` ficar exposta atrás de um proxy/terminador TLS externo, adicione a mesma configuração antes de `UseHttpsRedirection()`.
- **HTTPS obrigatório fora de `Development`:** tanto `WebApp:BaseUrl` quanto `WebApi:BaseUrl` são validados na inicialização para exigir `https://` em produção.
