using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModels;

namespace WebApp.Controllers;

[Authorize(Roles = PerfisAcesso.Administrador)]
public sealed class UsuariosController(
    UserManager<Users> usuarios,
    GerenciadorPerfis gerenciador,
    ILogger<UsuariosController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var contas = await usuarios.Users.OrderBy(usuario => usuario.Email).ToListAsync();
        var lista = new List<UsuarioPerfilViewModel>();
        foreach (var conta in contas)
        {
            var perfis = await usuarios.GetRolesAsync(conta);
            lista.Add(new UsuarioPerfilViewModel(conta.Id, conta.Email ?? "", conta.EmailConfirmed,
                perfis.Contains(PerfisAcesso.Administrador) ? PerfisAcesso.Administrador : PerfisAcesso.Consulta));
        }
        return View(lista);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AlterarPerfil(string id, string perfil)
    {
        if (string.IsNullOrWhiteSpace(id) || perfil is not (PerfisAcesso.Administrador or PerfisAcesso.Consulta))
            return BadRequest("Dados de perfil inválidos.");
        var conta = await usuarios.FindByIdAsync(id);
        if (conta == null)
            return NotFound();
        try
        {
            var alterado = await gerenciador.DefinirPerfilAsync(conta, perfil);
            TempData["PerfilSemAlteracao"] = !alterado;
            TempData["PerfilMensagem"] = alterado
                ? "Perfil atualizado. A conta precisará entrar novamente."
                : "A conta já possui esse perfil.";
        }
        catch (PerfilException ex)
        {
            logger.LogWarning(ex, "Não foi possível alterar o perfil de uma conta.");
            TempData["PerfilErro"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
