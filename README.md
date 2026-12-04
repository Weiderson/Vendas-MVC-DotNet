# Sistema de Projeção de Vendas

Aplicação ASP.NET Core MVC e Web API para consultar e gerenciar vendedores, vendas, metas e fotos, com painel anual e autenticação por perfis.

## Funcionalidades

- Painel anual por vendedor com metas, vendas e graficos.
- Cadastro e gestão de vendedores, vendas, metas e fotos.
- Inativação e reativação de vendedores sem excluir o histórico.
- Identity com perfis Consulta e Administrador.
- API REST versionada com autenticação JWT e Swagger em Development.

## Arquitetura

- `WebApp`: aplicação MVC, ASP.NET Core Identity e acesso ao painel.
- `WebApi`: API REST, regras de negócio e dados de demonstração.
- `WebAppUsers.db`: contas, senhas, perfis e sessões.
- `WebApi.db`: vendedores, vendas, metas e fotos.

O painel consulta diretamente `WebApi.db` em algumas telas. As operações de alteração são feitas pela API sobre o mesmo banco de negócio.

## Requisitos

- .NET 10 SDK.
- PowerShell no Windows.
- Chave JWT e chave interna Base64 distintas, compartilhadas pelos projetos.

## Executar localmente

Configure as duas chaves conforme [Segredos](#segredos-e-produção).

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

## Telas do sistema

As capturas abaixo apresentam os principais fluxos da aplicação.

<details open>
<summary>1. Página inicial — Visão geral do sistema</summary>

<p align="center"><img src="docs/images/01-pagina-inicial.png" alt="Página inicial do sistema" width="900"></p>
</details>

<details>
<summary>2. Tela de login — Acesso com e-mail e senha</summary>

<p align="center"><img src="docs/images/02-tela-login.png" alt="Tela de autenticação" width="900"></p>
</details>

<details>
<summary>3. Cadastro de conta — Criação de nova conta</summary>

<p align="center"><img src="docs/images/03-cadastro-conta.png" alt="Tela de cadastro de conta" width="900"></p>
</details>

<details>
<summary>4. Painel de projeção anual — Metas e vendas por vendedor</summary>

<p align="center"><img src="docs/images/04-painel-projecao.png" alt="Painel anual de vendas e metas" width="900"></p>
</details>

<details>
<summary>5. API Venda — Gestão de vendas pela API</summary>

<p align="center"><img src="docs/images/05-api-vendas.png" alt="Tela de gestão de vendas" width="900"></p>
</details>

<details>
<summary>6. API Vendedores — Gestão dos vendedores</summary>

<p align="center"><img src="docs/images/06-api-vendedores.png" alt="Tela de gestão de vendedores" width="900"></p>
</details>

<details>
<summary>7. API Projeção — Gestão das metas anuais</summary>

<p align="center"><img src="docs/images/07-api-projecao.png" alt="Tela de gestão de metas" width="900"></p>
</details>

<details>
<summary>8. Gestão de usuários — Perfis de acesso</summary>

<p align="center"><img src="docs/images/08-gestao-usuarios.png" alt="Tela de gestão de usuários e perfis" width="900"></p>
</details>

<details>
<summary>9. Confirmação de e-mail — Validação da conta</summary>

<p align="center"><img src="docs/images/09-confirmacao-email.png" alt="Tela de confirmação de e-mail" width="900"></p>
</details>

<details>
<summary>10. Perfil Consulta — Alterações restritas</summary>

<p align="center"><img src="docs/images/10-perfil-consulta.png" alt="Tela exibida para perfil Consulta" width="900"></p>
</details>

<details>
<summary>11. Erro da API — Orientação sobre falhas</summary>

<p align="center"><img src="docs/images/11-erro-api.png" alt="Tela de erro durante requisição da API" width="900"></p>
</details>

## Dados de demonstração

O seed cria, em banco vazio:

- 6 vendedores: 5 contratados e 1 externo.
- 60 vendas: 5 vendas por vendedor em 2025 e 5 em 2026.
- Meta de R$ 4.000.000 em 2025.
- Meta de R$ 4.300.000 em 2026.
- 6 fotos de demonstração.

Dados existentes não são substituídos pela inicialização.
O relacionamento de um vendedor deve ser Contratado ou Externo.
Nos detalhes cadastrais, as datas são apresentadas no horário de Brasília;
valores antigos sem fuso são interpretados como UTC, sem modificar o banco.

A API aplica as migrações SQLite ao iniciar. Antes de atualizar, faça backup do banco:
a migração de vínculos interrompe a inicialização se encontrar vendas ou fotos órfãs,
fotos duplicadas ou índices/gatilhos personalizados nas tabelas afetadas; revise os
dados antes de tentar novamente.

Projeções excluídas logicamente não aparecem nas consultas e não podem ser alteradas.
O ano continua reservado: cadastrar outra projeção para esse ano retorna conflito.

## Perfis

- **Consulta:** pode listar e consultar dados.
- **Administrador:** pode cadastrar, alterar e excluir registros e gerenciar perfis.

Novas contas recebem o perfil Consulta. O primeiro administrador é configurado depois do cadastro e da confirmação do e-mail:

```powershell
dotnet run --project .\WebApp\WebApp.csproj -- --configurar-administrador
```

O sistema protege o último administrador contra rebaixamento.

## Segredos e produção

As chaves JWT e interna precisam ser configuradas nos dois projetos antes da execução. Veja [Configuração das chaves](docs/configuracao-chaves.md) para instruções e cuidados em produção.

## Testes

Os testes oficiais usam xUnit e cobrem regras unitarias e cenarios integrados com bancos e servidores temporarios.

```powershell
dotnet restore .\WebApp\WebApp.csproj
dotnet restore .\WebApi\WebApi.csproj
dotnet test .\tests\Vendas.IntegrationTests\Vendas.IntegrationTests.csproj
```

## Documentação

- [Auditoria completa da API](docs/auditoria-completa-api.md)

Ainda não há executável ou instalador de apresentação disponível para download.

## Estrutura principal

- `WebApp/` - MVC, Identity e painel.
- `WebApi/` - API REST, modelos, migrations e seed.
- `RazorClassLibrary/` - componentes Razor compartilhados.
- `tests/Vendas.IntegrationTests/` - testes xUnit.

## Tecnologias

1. .NET 10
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
