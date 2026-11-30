using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HairFlow.Controllers;

public sealed class AccountController : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ModelState.Remove(nameof(LoginViewModel.ReturnUrl));
        return View(new LoginViewModel { ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
    }

    [AllowAnonymous, HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model, [FromServices] AccountService accounts, CancellationToken ct)
    {
        if (!ModelState.IsValid) { model.Contrasena = ""; ModelState.SetModelValue(nameof(model.Contrasena), "", ""); return View(model); }
        var user = await accounts.AuthenticateAsync(model.Correo, model.Contrasena, ct);
        var principal = user is null ? null : await accounts.PrincipalAsync(user, ct);
        model.Contrasena = "";
        ModelState.Remove(nameof(model.Contrasena));
        if (principal is null)
        {
            ModelState.AddModelError("", "No se pudo iniciar sesión con los datos indicados.");
            return View(model);
        }
        await HttpContext.SignInAsync(principal, new AuthenticationProperties { IsPersistent = false });
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : RedirectToAction("Index", "Dashboard");
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [AllowAnonymous, HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Register(RegisterViewModel model, [FromServices] RegistrationService registration, CancellationToken ct)
    {
        if (ModelState.IsValid && await registration.RegisterAsync(model, ct))
        {
            TempData["Success"] = "Cuenta creada. Ya puedes iniciar sesión.";
            return RedirectToAction(nameof(Login));
        }
        if (ModelState.IsValid) ModelState.AddModelError("", "No se pudo registrar la cuenta con los datos indicados.");
        model.Contrasena = ""; model.Confirmacion = "";
        ModelState.SetModelValue(nameof(model.Contrasena), "", ""); ModelState.SetModelValue(nameof(model.Confirmacion), "", "");
        return View(model);
    }

    [Authorize(Roles = "cliente"), HttpGet]
    public IActionResult BecomeOwner() => View();

    [Authorize(Roles = "cliente"), HttpPost]
    public async Task<IActionResult> BecomeOwner(bool confirm, [FromServices] RegistrationService registration, CancellationToken ct)
    {
        if (!confirm) { ModelState.AddModelError("", "Confirma que deseas activar tu perfil de propietario."); return View(); }
        await registration.PromoteAsync(AccountService.UserId(User), ct);
        return RedirectToAction("Index", "Dashboard", new { role = "propietario" });
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Denied() { Response.StatusCode = 403; return View(); }
}
