using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using System.Net.Mail;
using System.Text;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModels;

namespace WebApp.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<Users> signInManager;
        private readonly UserManager<Users> userManager;
        private readonly IResetEmailSender resetEmailSender;
        private readonly ILogger<AccountController> logger;

        public AccountController(
            SignInManager<Users> signInManager,
            UserManager<Users> userManager,
            IResetEmailSender resetEmailSender,
            ILogger<AccountController> logger)
        {
            this.signInManager = signInManager;
            this.userManager = userManager;
            this.resetEmailSender = resetEmailSender;
            this.logger = logger;
        }

        public IActionResult Login()
        { return View(); }

        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var result = await signInManager.PasswordSignInAsync(
                    model.Email,
                    model.Password,
                    model.RememberMe,
                    false);

                if (result.Succeeded)
                {
                    ViewData["usuario"] = model.Email.ToLower().ToString();
                    return RedirectToAction("Index", "Home");
                }
                else
                {
                    ViewData["messagem"] = "E-mail ou senha estão incorretos!";
                    ModelState.AddModelError(string.Empty, "E-mail ou senha estão incorretos!");
                    return View(model);
                }
            }
            return View(model);
        }

        public IActionResult Register()
        { return View(); }

        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = await userManager.FindByEmailAsync(model.Email);

                if (user == null)
                {
                    Users users = new Users { FullName = model.Name, Email = model.Email, UserName = model.Email };

                    var result = await userManager.CreateAsync(users, model.Password);

                    if (result.Succeeded)
                    {
                        return RedirectToAction("Login", "Account");
                    }
                    else
                    {
                        ViewData["messagem"] = "Erro no processo de cadastro!";
                        foreach (var error in result.Errors)
                        {
                            ModelState.AddModelError(string.Empty, error.Description);
                        }
                        return View(model);
                    }
                }
                else
                {
                    ViewData["messagem"] = "Já existe um usuário cadastrado com o e-mail informado!";
                }
            }
            return View(model);
        }

        [HttpGet]
        public IActionResult VerifyEmail()
        { return View(); }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmail(VerifyEmailViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByEmailAsync(model.Email);
            if (user != null)
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
                var resetLink = Url.Action(
                    nameof(ChangePassword),
                    "Account",
                    new { email = model.Email, code },
                    Request.Scheme);

                if (resetLink == null)
                {
                    throw new InvalidOperationException("Não foi possível criar o link de redefinição de senha.");
                }

                try
                {
                    await resetEmailSender.SendPasswordResetAsync(
                        model.Email,
                        resetLink,
                        HttpContext.RequestAborted);
                }
                catch (SmtpException ex)
                {
                    logger.LogError(ex, "Não foi possível enviar o e-mail de redefinição de senha.");
                    ModelState.AddModelError(string.Empty, "Não foi possível enviar o e-mail. Tente novamente mais tarde.");
                    return View(model);
                }
                catch (InvalidOperationException ex)
                {
                    logger.LogError(ex, "A configuração de e-mail para redefinição de senha é inválida.");
                    ModelState.AddModelError(string.Empty, "A recuperação de senha está temporariamente indisponível.");
                    return View(model);
                }
            }

            TempData["StatusMessage"] =
                "Se houver uma conta com esse e-mail, enviaremos um link para redefinir sua senha.";
            return RedirectToAction(nameof(VerifyEmail));
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult ChangePassword(string? email, string? code)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            {
                return BadRequest("É necessário usar um link válido de redefinição de senha.");
            }

            Response.Headers["Referrer-Policy"] = "no-referrer";
            return View(new ChangePasswordViewModel { Email = email, Code = code });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "O link de redefinição de senha é inválido ou expirou.");
                return View(model);
            }

            string token;
            try
            {
                token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Code));
            }
            catch (FormatException)
            {
                ModelState.AddModelError(string.Empty, "O link de redefinição de senha é inválido ou expirou.");
                return View(model);
            }

            var result = await userManager.ResetPasswordAsync(user, token, model.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, "A nova senha não atende aos requisitos de segurança.");
                }

                return View(model);
            }

            TempData["StatusMessage"] = "Sua senha foi redefinida. Agora você já pode entrar no sistema.";
            return RedirectToAction(nameof(Login));
        }

        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }
    }
}