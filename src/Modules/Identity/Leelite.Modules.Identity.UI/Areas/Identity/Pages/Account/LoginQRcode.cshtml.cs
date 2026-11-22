using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Leelite.Modules.Identity.UI.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class LoginQRcodeModel : PageModel
    {
        public void OnGet()
        {
        }
    }
}
