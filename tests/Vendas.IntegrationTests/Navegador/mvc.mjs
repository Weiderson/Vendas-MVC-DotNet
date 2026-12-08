import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { readFile, readdir } from 'node:fs/promises';
import { join } from 'node:path';
import { setTimeout as esperar } from 'node:timers/promises';

const [, , base] = process.argv;
const perfil = join(process.cwd(), 'perfil-navegador');
const navegador = spawn(process.env.VENDAS_NAVEGADOR, [
  '--headless=new', '--remote-debugging-port=0', '--disable-background-networking',
  '--no-first-run', '--user-data-dir=' + perfil, 'about:blank'
], { windowsHide: true, stdio: ['ignore', 'ignore', 'inherit'] });

async function ate(verificar, mensagem) {
  for (let tentativa = 0; tentativa < 100; tentativa++) {
    const valor = await verificar();
    if (valor) return valor;
    await esperar(150);
  }
  throw Error(mensagem);
}

let canal;
let id = 0;
const respostas = new Map();
async function enviar(method, params) {
  const atual = ++id;
  const resposta = new Promise(resolve => respostas.set(atual, resolve));
  canal.send(JSON.stringify({ id: atual, method, params }));
  const dados = await resposta;
  if (dados.error) throw Error(dados.error.message);
  return dados.result;
}

async function avaliar(expression) {
  const resposta = await enviar('Runtime.evaluate', { expression, returnByValue: true });
  if (resposta.exceptionDetails)
    throw Error(resposta.exceptionDetails.exception?.description ?? resposta.exceptionDetails.text);
  return resposta.result.value;
}

async function abrir(rota, seletor) {
  await enviar('Page.navigate', { url: base + rota });
  await ate(() => avaliar(`location.pathname === ${JSON.stringify(rota.split('?')[0])}
    && !!document.querySelector(${JSON.stringify(seletor)})`), `A tela ${rota} não abriu.`);
}

try {
  const porta = await ate(async () => {
    try {
      return (await readFile(join(perfil, 'DevToolsActivePort'), 'utf8')).split(/\r?\n/)[0];
    } catch (erro) {
      if (erro.code !== 'ENOENT') throw erro;
      return null;
    }
  }, 'O navegador não abriu.');
  const abas = await (await fetch('http://127.0.0.1:' + porta + '/json/list')).json();
  canal = new WebSocket(abas.find(aba => aba.type === 'page').webSocketDebuggerUrl);
  await once(canal, 'open');
  canal.addEventListener('message', evento => {
    const dados = JSON.parse(evento.data);
    respostas.get(dados.id)?.(dados);
    respostas.delete(dados.id);
  });

  await enviar('Emulation.setDeviceMetricsOverride', { width: 1440, height: 950, deviceScaleFactor: 1, mobile: false });
  await abrir('/Account/Login', 'input[name="Password"]');
  await avaliar(`(() => {
    const form = document.querySelector('form[action$="/Login"]');
    form.elements.Email.value = 'admin@example.invalid';
    form.elements.Password.value = ${JSON.stringify(process.env.VENDAS_TESTE_SENHA)};
    form.requestSubmit();
  })()`);
  await ate(() => avaliar('!!document.querySelector("form[action$=Logout]")'), 'O administrador de teste não entrou.');

  await abrir('/VendaApi', '#minhaTabela_wrapper .buttons-excel');
  const centavos = await avaliar(`(() => {
    const tabela = jQuery('#minhaTabela').DataTable();
    const linha = tabela.rows().nodes().toArray().find(tr => tr.cells[1].textContent.trim() === 'Venda sintética exportada');
    const saida = tabela.buttons.exportData().body.find(registro => registro[1] === 'Venda sintética exportada');
    return [linha?.cells[2].textContent.trim(), saida?.[2]];
  })()`);
  assert(centavos.every(valor => valor?.endsWith('137,42')), JSON.stringify(centavos));
  await enviar('Browser.setDownloadBehavior', { behavior: 'allow', downloadPath: process.cwd() });
  await avaliar('document.querySelector(".buttons-excel").click()');
  await ate(async () => (await readdir(process.cwd())).some(nome => nome.endsWith('.xlsx')), 'O Excel não foi gerado.');

  for (const largura of [390, 320]) {
    await enviar('Emulation.setDeviceMetricsOverride', { width: largura, height: 850, deviceScaleFactor: 1, mobile: true });
    for (const [rota, principais, detalhe] of [
      ['/VendedorApp?ano=2026', ['Vendedor', 'Total vendido'], ['.dtr-details [data-table-action="details"]', '#ModalDetalhes']],
      ['/VendedorApi', ['Vendedor', 'Ações'], ['.vendor-actions [data-vendor-action="details"]', '#ModalDetalhesVendedor']],
      ['/VendaApi', ['Vendedor', 'Valor']]
    ]) {
      await abrir(rota, '#minhaTabela_wrapper .dt-buttons');
      await ate(() => avaliar('!!document.querySelector("#minhaTabela tbody .dtr-control")'),
        `A linha expansível não apareceu em ${rota} a ${largura}px.`);
      const colunas = await avaliar(`(() => {
        const tabela = document.querySelector('#minhaTabela');
        return [...tabela.tHead.querySelectorAll('th')].filter(th => getComputedStyle(th).display !== 'none')
          .map(th => th.textContent.trim());
      })()`);
      assert(principais.every(coluna => colunas.includes(coluna)), `${rota} a ${largura}px: ${colunas.join(', ')}`);
      assert(!colunas.includes('ID'));
      await avaliar('document.querySelector("#minhaTabela tbody .dtr-control").click()');
      await ate(() => avaliar('Array.from(document.querySelectorAll(".dtr-title")).some(el => el.textContent.trim() === "ID")'),
        `O ID não apareceu na linha expandida em ${rota}.`);
      if (detalhe) {
        const [botao, modal] = detalhe;
        await avaliar(`document.querySelector(${JSON.stringify(botao)}).click()`);
        await ate(() => avaliar(`!!document.querySelector(${JSON.stringify(modal + '.show .details-photo')})`),
          `Os detalhes não carregaram em ${rota}.`);
        const janela = await avaliar(`(() => {
          const dialogo = document.querySelector(${JSON.stringify(modal + ' .modal-dialog')});
          const rect = dialogo.getBoundingClientRect();
          return { escala: Number.parseFloat(getComputedStyle(dialogo).zoom), cabe: rect.left >= 0 && rect.right <= innerWidth + 1 };
        })()`);
        assert.deepEqual(janela, { escala: .87, cabe: true });
      }
    }
  }
} finally {
  if (navegador.exitCode === null) {
    const saiu = once(navegador, 'exit');
    if (canal?.readyState === WebSocket.OPEN)
      canal.send(JSON.stringify({ id: ++id, method: 'Browser.close' }));
    else
      navegador.kill();
    await Promise.race([saiu, esperar(3000, null, { ref: false })]);
    if (navegador.exitCode === null) navegador.kill();
    await saiu;
  }
  canal?.close();
}
