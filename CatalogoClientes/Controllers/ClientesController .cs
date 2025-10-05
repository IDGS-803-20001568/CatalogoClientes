using Microsoft.AspNetCore.Mvc;

namespace CatalogoClientes.Controllers
{
    public class ClientesController : Controller
    {
        public IActionResult Index()
        {
            return View(); 
        }
    }
}
