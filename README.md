# Sistema de Projeção de Vendas

**ASP.NET Core MVC · .NET 10**

Acompanhe as vendas do ano, compare o realizado com a meta e consulte o desempenho de cada vendedor. Administradores também podem gerenciar vendas, vendedores, fotos, metas e perfis de acesso.

A versão atual do MVC inclui a interface revisada e uma demonstração sem login. [Conheça a interface atualizada](https://github.com/Weiderson/WebApp-WebApi-Vendas/tree/mvc-interface-atualizada)

## Visão geral

![Painel de projeção do MVC com dados fictícios, progresso da meta e resultados por vendedor](docs/images/painel-projecao.png)

O painel da imagem usa dados fictícios. Para abrir o painel, inicie a aplicação localmente e entre com uma conta confirmada.

## O que você pode fazer

- **Acompanhar resultados.** Consulte o total vendido, o progresso da meta anual e os detalhes de cada vendedor.
- **Gerenciar vendas e vendedores.** Cadastre vendas, atualize registros e fotos e inative vendedores preservando o histórico.
- **Gerenciar metas.** Cadastre e acompanhe as metas anuais.
- **Controlar o acesso.** O perfil **Consulta** pode visualizar os dados. Administradores podem alterar registros e gerenciar perfis.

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

Para testar os fluxos com dados fictícios, configure `Database__SeedDemoData=true` na API antes de iniciar com um banco de negócio vazio. O processo de carga preserva registros que já existem.

Faça uma cópia de segurança antes de atualizar um banco usado em outra instalação. As migrações verificam os vínculos de vendas e fotos. Projeções excluídas logicamente continuam reservando o ano de referência.

</details>

### Testes

```powershell
dotnet test ./tests/Vendas.IntegrationTests/Vendas.IntegrationTests.csproj
```

## Evolução do projeto

A primeira versão do MVC, em .NET 9, está disponível na tag [mvc-original-2025](https://github.com/Weiderson/WebApp-WebApi-Vendas/tree/mvc-original-2025).

A interface em Angular é mantida em um repositório separado. [Vendas-Angular-DotNet](https://github.com/Weiderson/Vendas-Angular-DotNet)

## Autor

**Weiderson Mendes Queiroz - Analista Desenvolvedor .NET**

- [LinkedIn](https://www.linkedin.com/in/weiderson)
- [E-mail](mailto:weidersn@protonmail.com)
