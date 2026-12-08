# Sistema de Projeção de Vendas

**ASP.NET Core MVC · .NET 10 · Interface atualizada**

Acompanhe as vendas do ano, compare o realizado com a meta e consulte o desempenho de cada vendedor. Administradores também podem gerenciar vendas, vendedores, fotos, metas e perfis de acesso.

## Visão geral

![Painel de projeção após o login, com resumo anual, progresso das metas, tabela de vendedores e detalhes da projeção](docs/images/painel-projecao.png)

A captura mostra o painel após o login, com dados fictícios. Para experimentar o sistema sem cadastro, escolha **Ver demonstração** na página inicial ou abra [a demonstração local](http://localhost:5085/Demonstracao) com a aplicação em execução.

## O que você pode fazer

- **Acompanhar resultados.** Consulte o total vendido, o progresso da meta anual e os detalhes de cada vendedor.
- **Gerenciar vendas e vendedores.** Cadastre vendas, atualize registros e fotos e inative vendedores preservando o histórico.
- **Gerenciar metas.** Cadastre e acompanhe as metas anuais.
- **Controlar o acesso.** O perfil **Consulta** pode visualizar os dados. Administradores podem alterar registros e gerenciar perfis.

## Pré-release para testes

O ZIP para Windows inclui a aplicação e a API. Instale o **ASP.NET Core Runtime 10**, extraia o pacote e siga o **LEIA-ME.md**. O **Iniciar.cmd** prepara automaticamente as chaves e os bancos SQLite na primeira execução.

[Baixar o ZIP para Windows](https://github.com/Weiderson/WebApp-WebApi-Vendas/releases/download/candidato-2026-12-08/Vendas-MVC-DotNet-candidato-2026-12-08.zip) · [Ver a pré-release e as notas](https://github.com/Weiderson/WebApp-WebApi-Vendas/releases/tag/candidato-2026-12-08)

## Executar localmente

Use o **SDK .NET 10** e o **PowerShell no Windows**. A configuração de desenvolvimento usa **SQLite**. Os endereços HTTP deste guia são para desenvolvimento local. Fora desse ambiente, use HTTPS na comunicação entre o WebApp e a API.

1. Configure as chaves JWT e interna nos dois projetos. [Guia de configuração das chaves](docs/configuracao-chaves.md)
2. Inicie a API em um terminal PowerShell, a partir da raiz do repositório.

```powershell
dotnet run --project ./WebApi/WebApi.csproj --launch-profile http
```

3. Inicie o WebApp em outro terminal, também na raiz.

```powershell
dotnet run --project ./WebApp/WebApp.csproj --launch-profile http
```

| Recurso | Endereço local |
| --- | --- |
| Página inicial | [Sistema de Vendas](http://localhost:5085/) |
| Demonstração sem login | [Demonstração](http://localhost:5085/Demonstracao) |
| Painel anual | [Projeção](http://localhost:5085/VendedorApp) |
| Gestão de vendas | [Vendas](http://localhost:5085/VendaApi) |
| Cadastro e consulta | [Vendedores](http://localhost:5085/VendedorApi) |
| Gestão de metas anuais | [Metas](http://localhost:5085/ProjecaoApi) |
| Documentação da API em desenvolvimento | [Swagger](http://localhost:5152/swagger) |

<details>
<summary>Avaliar os fluxos com login</summary>

Crie uma conta e confirme o e-mail. Em desenvolvimento, se o SMTP estiver desativado, consulte o link de confirmação no terminal do WebApp. As novas contas recebem o perfil **Consulta**.

Para definir o primeiro administrador, execute o comando abaixo e informe o e-mail de uma conta confirmada. Entre novamente depois de alterar o perfil.

```powershell
dotnet run --project ./WebApp/WebApp.csproj -- --configurar-administrador
```

</details>

### Instalar com um banco de negócio existente

Restaure o backup de `WebApi.db` e configure o mesmo caminho absoluto na API e no WebApp. Defina as duas variáveis no ambiente de cada serviço ou em uma sessão do PowerShell antes de iniciar ambos a partir dela.

```powershell
$bancoNegocio = (Resolve-Path -LiteralPath 'C:\Dados\Vendas\WebApi.db').Path
$env:ConnectionStrings__LocalDatabase = "Data Source=$bancoNegocio"
$env:Database__RequireExistingBusinessFile = 'true'
```

Com essa opção, os serviços encerram a inicialização se o caminho for relativo ou se o arquivo não existir. O banco de contas `WebAppUsers.db` tem configuração própria em `ConnectionStrings__LocalUsersDatabase`. Após iniciar, entre no sistema e confira uma venda conhecida na listagem e seu valor no painel do ano correspondente.

## Arquitetura

| Parte | Responsabilidade |
| --- | --- |
| `WebApp/` | Interface ASP.NET Core MVC, autenticação com Identity e painel. |
| `WebApi/` | API REST versionada, autenticação JWT, regras de negócio, migrações e dados de exemplo. |
| `RazorClassLibrary/` | Componentes Razor compartilhados. |
| `tests/Vendas.IntegrationTests/` | Testes xUnit com bancos e serviços temporários. |

O WebApp mantém as contas em um banco separado. O painel consulta o banco de negócio e as alterações passam pela API. A interface usa DataTables nas listagens e Chart.js nos gráficos. [Auditoria técnica da API](docs/auditoria-completa-api.md)

<details>
<summary>Dados de demonstração e migrações</summary>

A demonstração pública usa dados fictícios próprios. Para testar também os fluxos com login, configure `Database__SeedDemoData=true` na API antes de iniciar com um banco de negócio vazio. O processo de carga preserva registros que já existem.

Faça uma cópia de segurança antes de atualizar um banco usado em outra instalação. As migrações verificam os vínculos de vendas e fotos. Projeções excluídas logicamente continuam reservando o ano de referência.

</details>

### Testes

```powershell
dotnet test ./tests/Vendas.IntegrationTests/Vendas.IntegrationTests.csproj
```

## Evolução do projeto

- A [versão anterior do MVC em .NET 10](https://github.com/Weiderson/WebApp-WebApi-Vendas/tree/main) está na branch `main`.
- A [versão original em .NET 9](https://github.com/Weiderson/WebApp-WebApi-Vendas/tree/mvc-original-2025) está na tag `mvc-original-2025`.
- A [versão Angular](https://github.com/Weiderson/Vendas-Angular-DotNet) tem repositório próprio.

## Autor

**Weiderson Mendes Queiroz - Analista Desenvolvedor .NET**

- [LinkedIn](https://www.linkedin.com/in/weiderson)
- [E-mail](mailto:weidersn@protonmail.com)
