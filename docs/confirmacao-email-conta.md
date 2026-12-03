Identidade · WebApp · JWT

# Confirmação de e-mail da conta

O cadastro cria a conta no ASP.NET Core Identity, mas o login e a emissão de JWT
só são liberados depois que o usuário confirma que tem acesso ao endereço de e-mail.

## O que acontece no fluxo

1. O usuário se cadastra em `http://localhost:5085/Account/Register`.
2. O Identity salva a conta com o e-mail ainda não confirmado. A senha é armazenada pelo Identity como hash, não em texto aberto.
3. O WebApp gera um token temporário de confirmação e envia um link para o endereço informado.
4. Ao abrir o link, a página pede uma confirmação explícita. A conta só é marcada como confirmada depois de clicar no botão da página.
5. Após a confirmação, o usuário pode entrar no WebApp e solicitar um JWT para a API.

O banco guarda o estado da conta, incluindo `EmailConfirmed`. O código temporário
vai no link; não o copie para o Git nem o compartilhe. A abertura do link é um GET que mostra
a página de confirmação; a alteração da conta ocorre no POST protegido por antifalsificação.

## Desenvolvimento local sem SMTP

Em ambiente `Development`, se `Smtp:Host` ou
`Smtp:FromAddress` não estiver configurado, o WebApp não tenta enviar um e-mail
real. Em vez disso, registra o link de confirmação nos logs locais.

1. Inicie o WebApp em um terminal PowerShell, na raiz do repositório:

`dotnet run --project .\WebApp\WebApp.csproj --launch-profile http`

2. Deixe esse terminal aberto e faça o cadastro em `http://localhost:5085/Account/Register`.
3. Volte ao terminal do WebApp e procure a mensagem `Email confirmation link for`.
4. Copie o link completo que aparece na mesma entrada do log e abra-o no navegador.
5. Na página carregada, clique em **Confirmar e-mail**.

O log pode conter o endereço de e-mail e um token temporário. Use essa opção apenas localmente
e não publique a saída do terminal.

## Reenviar o link

Se o link expirou, não chegou ou a conta foi criada antes desta funcionalidade, acesse
`http://localhost:5085/Account/ResendConfirmation`, informe o e-mail e solicite outro.
A resposta da tela é genérica para não revelar se determinado endereço possui uma conta.

Em Development sem SMTP, o novo link aparece nos logs do WebApp. Em outros ambientes, verifique
a caixa de entrada e a pasta de spam. O link anterior deixa de ser necessário após confirmar
o endereço.

## Configurar SMTP para receber e-mails

Para enviar mensagens reais, configure SMTP no User Secrets do projeto WebApp. Os comandos
abaixo são exemplos: substitua host, remetente e credenciais pelos valores do provedor.

```
dotnet user-secrets set "Smtp:Host" "smtp.seu-provedor.example" --project .\WebApp\WebApp.csproj
dotnet user-secrets set "Smtp:Port" "587" --project .\WebApp\WebApp.csproj
dotnet user-secrets set "Smtp:EnableSsl" "true" --project .\WebApp\WebApp.csproj
dotnet user-secrets set "Smtp:FromAddress" "nao-responda@seu-dominio.example" --project .\WebApp\WebApp.csproj
dotnet user-secrets set "Smtp:UserName" "seu-usuario-smtp" --project .\WebApp\WebApp.csproj
dotnet user-secrets set "Smtp:Password" "sua-senha-smtp" --project .\WebApp\WebApp.csproj
```

- `Smtp:Host` e `Smtp:FromAddress` são obrigatórios para enviar.
- A porta padrão é `587`; SSL/TLS é habilitado por padrão.
- `Smtp:UserName` e `Smtp:Password` devem ser configurados juntos, se o provedor exigir autenticação.
- Depois de alterar os User Secrets, reinicie o WebApp.
- Em produção, defina os mesmos valores no gerenciador de segredos do ambiente; nunca os inclua em arquivos versionados.

O mesmo serviço de e-mail também envia mensagens de redefinição de senha. Sem SMTP em Development,
os links de confirmação e redefinição são registrados nos logs locais. Fora de Development,
a falta de configuração é registrada como erro e não há fallback para expor o link.

## Confirmar e então solicitar o JWT

O login do Identity e o endpoint de token recusam contas cujo e-mail ainda não foi confirmado.
Depois de confirmar, mantenha API e WebApp em execução e use o fluxo já documentado:

1. Inicie a API em `http://localhost:5152` e o WebApp em `http://localhost:5085`.
2. Envie `POST http://localhost:5152/api/v1/auth/login` com `email` e `password` da conta confirmada.
3. Copie `access_token` e cole-o em **Authorize** no Swagger, sem digitar o prefixo `Bearer`.

O token de acesso dura 15 minutos. A confirmação de e-mail não é o JWT: ela é uma etapa única
para liberar o cadastro; o JWT é solicitado separadamente para chamar as operações protegidas.

## Problemas comuns

### Não encontro o link em Development

Confirme que o WebApp está rodando em ambiente `Development`, procure no terminal
que iniciou o WebApp e confira se a mensagem `Email confirmation link for` foi registrada.
Se SMTP estiver configurado, verifique a caixa de entrada em vez dos logs.

### O link diz que é inválido ou expirou

Solicite outro em `/Account/ResendConfirmation`. Não altere manualmente o parâmetro
`code` do link.

### O login ou a solicitação de token retorna erro

Primeiro confirme o e-mail. Em seguida, confira se a senha está correta, se o WebApp e a API estão
acessíveis e se as duas aplicações usam a mesma configuração de assinatura JWT.

### O envio SMTP falha

Verifique host, porta, SSL, remetente e credenciais nos User Secrets. O WebApp registra os detalhes
técnicos do erro no log local; não compartilhe credenciais ou links com tokens.
