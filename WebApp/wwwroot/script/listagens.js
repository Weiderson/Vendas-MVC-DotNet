(function () {
    const moeda = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

    window.organizarListagemMvc = function (tabela, painel, calcularTotal = false) {
        tabela.ready(function () {
            const container = tabela.table().container();
            const busca = painel.querySelector('[data-mvc-busca]');
            const exportacao = painel.querySelector('[data-mvc-exportacao]');
            const contagem = painel.querySelector('[data-mvc-contagem]');
            const total = painel.querySelector('[data-mvc-total]');
            const campoBusca = container.querySelector('.dt-search');
            const botoes = container.querySelector('.dt-buttons');
            if (busca && campoBusca) {
                const rotulo = campoBusca.querySelector('label');
                if (rotulo && busca.dataset.mvcBusca) rotulo.textContent = busca.dataset.mvcBusca;
                busca.append(campoBusca);
            }
            if (exportacao && botoes) exportacao.append(botoes);

            function atualizar() {
                const { recordsDisplay, recordsTotal } = tabela.page.info();
                if (contagem) contagem.textContent = `${recordsDisplay} de ${recordsTotal} registros`;
                if (calcularTotal && total) {
                    const centavos = tabela.rows({ search: 'applied' }).nodes().toArray()
                        .reduce((soma, linha) => soma + Math.round(Number(linha.cells[2].dataset.order) * 100), 0);
                    total.textContent = moeda.format(centavos / 100);
                }
            }

            tabela.on('draw', atualizar);
            atualizar();
        });
    };
})();
