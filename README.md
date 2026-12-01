# Sistema de Projeção de Vendas com API integrada - 2025

> [!WARNING]
> **Atenção:** Esta branch (`main`) contém apenas a versão inicial do projeto e está congelada.
>
> Todas as atualizações e novidades estão sendo desenvolvidas na branch **[atualizacao](../../tree/atualizacao)**.

### AUTOR
<ins>WEIDERSON MENDES QUEIROZ - ANALISTA DESENVOLVEDOR .NET</ins>

+ LINKDIN www.linkedin.com/in/weiderson

+ EMAIL weidersn@protonmail.com

### RECURSOS
+ Net 9.0
+ RCL
+ Chart JS  
+ Autenticação e Autorização (Identity)
+ Versionamento
+ SQL Server

### SQL SCRIPTS/EF MIGRATIONS
+ Os scripts estão na pasta SqlScripts
+ APP  
  - dotnet ef database update --project WebApp.csproj (Usuarios)
+ API 
  - dotnet ef database update --project WebAPI.csproj (Vendas)

### PROJECAO
+ Será possível adicionar/alterar/excluir uma registro através do acesso externo à API.

### VENDA
+ Será possível adicionar/alterar/excluir uma registro através do acesso externo à API.

### VENDEDOR
+ Será possível detalhar/excluir uma registro através da APP.
+ Será possível adicionar/alterar/excluir um registro através do acesso externo à API.

### USUARIOS
+ Login: usuario1@email.com 
+ Senha: senha12345 

### API VERSOES 
+ V1 - Projeção, Venda e Vendedor(Exclusão Lógica).
+ V2 - Vendedor(Exclusão Física)
+ V3 - Foto(Vendedor)

### APP 
+ Somente Exclusão Lógica.

### LINKS EXTERNOS
+ SQL Server
https://www.microsoft.com/pt-br/sql-server/sql-server-downloads

+ VISUAL STUDIO
https://visualstudio.microsoft.com/pt-br/downloads/
