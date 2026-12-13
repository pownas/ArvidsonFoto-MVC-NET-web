using ArvidsonFoto.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace ArvidsonFoto.ViewComponents;

public class GuestbookEntriesViewComponent(IGuestBookService guestBookService) : ViewComponent
{
    public IViewComponentResult Invoke() => View(guestBookService.GetAll());
}
