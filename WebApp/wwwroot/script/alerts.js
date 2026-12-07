(function () {
    const timers = new WeakMap();
    const temporarios = new Set(['success', 'edit', 'delete', 'info']);
    const tipos = ['success', 'edit', 'delete', 'info', 'warning', 'danger'];

    function esconder(aviso) {
        clearTimeout(timers.get(aviso));
        timers.delete(aviso);
        aviso.classList.add('d-none');
    }

    function iniciarTemporizador(aviso) {
        clearTimeout(timers.get(aviso));
        timers.set(aviso, setTimeout(() => esconder(aviso), 3250));
    }

    function habilitarFechamento(aviso) {
        let botao = aviso.querySelector('[data-hide-alert], [data-bs-dismiss="alert"]');
        if (!botao) {
            botao = document.createElement('button');
            botao.type = 'button';
            botao.className = 'btn-close';
            botao.dataset.hideAlert = '';
            botao.setAttribute('aria-label', 'Fechar aviso');
            aviso.append(botao);
        }
        botao.classList.remove('d-none');
    }

    window.mostrarAvisoMvc = function (id, mensagem, tipo) {
        const aviso = document.getElementById(id);
        aviso.classList.remove('d-none', ...tipos.map(item => 'alert-' + item));
        aviso.classList.add('alert-' + tipo);
        aviso.setAttribute('role', tipo === 'warning' || tipo === 'danger' ? 'alert' : 'status');
        aviso.querySelector('.alert-message').textContent = mensagem;
        habilitarFechamento(aviso);
        clearTimeout(timers.get(aviso));
        if (temporarios.has(tipo)) iniciarTemporizador(aviso);
    };

    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('.alert[data-aviso]').forEach(function (aviso) {
            if (!aviso.textContent.trim()) return;
            habilitarFechamento(aviso);
            if (aviso.dataset.aviso === 'temporario') iniciarTemporizador(aviso);
        });
    });

    document.addEventListener('click', function (event) {
        const botao = event.target.closest('[data-hide-alert]');
        const aviso = botao?.closest('.alert');
        if (aviso) esconder(aviso);
    });
})();
