using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
namespace RetailManagementSystem.Controllers;
[AllowAnonymous]
public class HomeController:Controller { public IActionResult Error()=>View(); }
