using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
namespace HairFlow.Controllers;
[AllowAnonymous]
public class HomeController : Controller
{
    public IActionResult Index() => View();
    public IActionResult Error() => View();
}
