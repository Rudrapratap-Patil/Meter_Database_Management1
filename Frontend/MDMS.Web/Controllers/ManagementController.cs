using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Models;

namespace MDMS.Web.Controllers;

/// <summary>Validated Phase 1 form previews. These actions intentionally never persist data.</summary>
public sealed class ManagementController : Controller
{
    [HttpGet("/zone/meters/new")]
    public IActionResult AddMeter() { ViewBag.RoleKey="zone"; ViewBag.Active="Meter Management"; ViewBag.FormTitle="Add Meter"; ViewBag.FormType="meter"; return View("PreviewForm",new MeterPreviewForm()); }
    [HttpPost("/zone/meters/new")]
    [ValidateAntiForgeryToken]
    public IActionResult AddMeter(MeterPreviewForm model)
    {
        ViewBag.RoleKey="zone"; ViewBag.Active="Meter Management"; ViewBag.FormTitle="Add Meter"; ViewBag.FormType="meter";
        if (!ModelState.IsValid) return View("PreviewForm",model);
        TempData["FormNotice"]="Form validation passed. Phase 1 is read-only: no meter was created or saved.";
        return Redirect("/zone/meters");
    }

    [HttpGet("/zone/users/new")]
    public IActionResult AddCustomer() { ViewBag.RoleKey="zone"; ViewBag.Active="User Management"; ViewBag.FormTitle="Add Customer"; ViewBag.FormType="customer"; return View("PreviewForm",new CustomerPreviewForm()); }
    [HttpPost("/zone/users/new")]
    [ValidateAntiForgeryToken]
    public IActionResult AddCustomer(CustomerPreviewForm model)
    {
        ViewBag.RoleKey="zone"; ViewBag.Active="User Management"; ViewBag.FormTitle="Add Customer"; ViewBag.FormType="customer";
        if (!ModelState.IsValid) return View("PreviewForm",model);
        TempData["FormNotice"]="Form validation passed. Phase 1 is read-only: no customer was created or saved.";
        return Redirect("/zone/users");
    }

    [HttpGet("/enterprise/zones/new")]
    public IActionResult AddZone() { ViewBag.RoleKey="enterprise"; ViewBag.Active="Zone Management"; ViewBag.FormTitle="Add Zone"; ViewBag.FormType="zone"; return View("PreviewForm",new ZonePreviewForm()); }
    [HttpPost("/enterprise/zones/new")]
    [ValidateAntiForgeryToken]
    public IActionResult AddZone(ZonePreviewForm model)
    {
        ViewBag.RoleKey="enterprise"; ViewBag.Active="Zone Management"; ViewBag.FormTitle="Add Zone"; ViewBag.FormType="zone";
        if (!ModelState.IsValid) return View("PreviewForm",model);
        TempData["FormNotice"]="Form validation passed. Phase 1 is read-only: no zone was created or saved.";
        return Redirect("/enterprise/zones");
    }
}
