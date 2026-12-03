Validação ponta a ponta

# Plano de testes do sistema

Matriz para validar o WebApp, a WebApi, os bancos SQLite, a identidade,
os endpoints protegidos por JWT, a interface, os dados gráficos e a implantação.

## 1. Ordem de execução

1. Compilação e inicialização dos dois projetos.
2. Banco, migração, bootstrap e dados iniciais.
3. Cadastro, confirmação, login, lockout e redefinição de senha.
4. Emissão e validação de JWT.
5. Endpoints REST de vendedores, vendas, projeções e fotos.
6. Painel, DataTable, indicadores, gráfico e atualização sem reload.
7. Configuração HTTPS, URLs de implantação e comunicação entre serviços.

## 2. Matriz de testes

| Área | Caso de teste | Resultado esperado | Tipo |
| --- | --- | --- | --- |
| Build | Compilar WebApp e WebApi. | Build concluído sem erros e sem avisos novos. | Automático |
| SQLite | Iniciar banco vazio e banco existente. | Migração cria ou valida o schema sem perder dados. | Integração |
| Cadastro | Cadastrar e-mail novo e e-mail duplicado. | Primeiro cria conta; segundo informa duplicidade. | Automático/UI |
| Confirmação | Confirmar link válido, expirado e já utilizado. | Somente o válido confirma; restantes são rejeitados com mensagem segura. | Automático/UI |
| Login web | Senha correta, incorreta e conta não confirmada. | Acesso esperado, mensagem segura e confirmação exigida. | Automático/UI |
| Lockout | Executar cinco tentativas inválidas seguidas. | Conta bloqueada por quinze minutos; senha redefine bloqueio e contador. | Automático/UI |
| JWT | Gerar token para conta confirmada; validar issuer, audience, validade e assinatura. | Token válido por quinze minutos e sem dados de conta não confirmada. | Automático |
| API Auth | Login sem e-mail confirmado, senha correta, senha inválida e usuário inexistente. | Todos retornam `401` sem revelar detalhes. | Integração |
| Vendedores | Listar, consultar, adicionar, atualizar, inativar e reativar. | Códigos e estado persistido conforme o recurso existente. | Integração |
| Vendas | Adicionar venda com vendedor válido e inválido; valor zero ou negativo. | Somente dados válidos são persistidos. | Integração |
| Projeções | Criar ano inválido, ano duplicado e valor negativo ou zero. | Rejeição com `400`; consulta ausente retorna `404`. | Integração |
| Fotos | Enviar PNG/JPEG válido, arquivo grande, assinatura falsa e vendedor inexistente. | Arquivo válido aceita; demais casos retornam respostas específicas. | Integração |
| UI vendas | Carregar a página e verificar erro de API indisponível. | Lista ou página de erro segura; nenhuma exceção aparece ao usuário. | UI |
| UI vendedores | Inativar, reativar e alternar “Exibir inativos”. | DataTable e indicadores são atualizados sem reload. | UI |
| Gráficos | Comparar totais, projeção, melhores desempenhos e percentuais após mudanças. | Todos os componentes refletem o mesmo estado do banco. | UI/integrado |
| Implantação | Validar URLs ausentes, HTTP fora de Development e HTTPS válido. | Falha clara na inicialização ou comunicação HTTPS bem-sucedida. | Configuração |

## 3. Automação recomendada

**Prioridade inicial:** criar projeto de testes xUnit com EF Core SQLite
em memória temporária e injeção dos serviços da aplicação. Depois, adicionar testes
de integração HTTP com ambiente isolado.

### Primeira entrega

- JWT: emissão, claims, validade e rejeição de conta não confirmada.
- Lockout: contador, bloqueio e liberação após redefinição.
- Vendedores: inativação, reativação e inexistência.
- Vendas: validação de vendedor e valor.
- Projeções: ano e existência do recurso.
- Fotos: limite, tipo e assinatura.

### Segunda entrega

- Integração WebApi com banco SQLite temporário.
- Integração WebApp com Identity e HttpClient fake.
- Teste de UI manual ou Playwright para o painel.

## 4. Critérios de conclusão

- Zero falha nos cenários críticos.
- Sem exceção de banco ou segredo exposto ao usuário.
- Build dos projetos sem avisos nem erros.
- URL, JWT, lockout e confirmação validados em Development e no formato HTTPS de produção.
- Dados do painel permanecem consistentes após inativar ou reativar vendedor.

**Ponto atual:** não existe projeto de testes no repositório. A primeira
validação disponível é o build dos dois aplicativos, já concluído em passes anteriores.
Os testes HTTP e de interface ainda não foram executados automaticamente.
