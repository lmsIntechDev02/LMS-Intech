using Microsoft.AspNet.Identity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Http.Results;
using System.Web.Mvc;
using System.Web;
using System.Web.Mvc;
using Microsoft.AspNet.Identity;
using Microsoft.Owin.Security;

using System;
namespace LeaveON.Helper
{





  public class InactivityTimeoutAttribute : ActionFilterAttribute
  {
    public const string LastActivityKey = "LastActivityTimeUtc";
    public const string RememberMeKey = "RememberMe";

    private const int RememberMeTimeoutMinutes = 10080; // 7 days
    private const int NormalTimeoutMinutes = 90;

    public override void OnActionExecuting(
        ActionExecutingContext filterContext)
    {
      var context = filterContext.HttpContext;

      if (context.User?.Identity?.IsAuthenticated != true)
      {
        base.OnActionExecuting(filterContext);
        return;
      }

      string controller = filterContext.ActionDescriptor
          .ControllerDescriptor.ControllerName;

      string action = filterContext.ActionDescriptor.ActionName;

      // Exclude Account authentication actions.
      if (controller.Equals("Account",
              StringComparison.OrdinalIgnoreCase) &&
          (action.Equals("Login", StringComparison.OrdinalIgnoreCase) ||
           action.Equals("Resume", StringComparison.OrdinalIgnoreCase) ||
           action.Equals("LogOff", StringComparison.OrdinalIgnoreCase)))
      {
        base.OnActionExecuting(filterContext);
        return;
      }

      // Ignore background AJAX requests.
      if (context.Request.IsAjaxRequest())
      {
        base.OnActionExecuting(filterContext);
        return;
      }

      var session = context.Session;

      if (session == null)
      {
        SignOutAndRedirect(filterContext);
        return;
      }

      // Get persistent authentication ticket.
      var authTicket = context.GetOwinContext()
          .Authentication
          .AuthenticateAsync(
              DefaultAuthenticationTypes.ApplicationCookie)
          .GetAwaiter()
          .GetResult();

      bool rememberMe =
          authTicket?.Properties?.IsPersistent == true;

      // Save Remember Me state for other application components if needed.
      session[RememberMeKey] = rememberMe;

      int timeoutMinutes = rememberMe
          ? RememberMeTimeoutMinutes
          : NormalTimeoutMinutes;

      object value = session[LastActivityKey];

      // Session may be lost after browser restart.
      // If the persistent authentication cookie is valid,
      // initialize the activity timestamp instead of logging out.
      if (!(value is DateTime lastActivity))
      {
        session[LastActivityKey] = DateTime.UtcNow;

        base.OnActionExecuting(filterContext);
        return;
      }

      // Check inactivity timeout.
      if (DateTime.UtcNow - lastActivity >=
          TimeSpan.FromMinutes(timeoutMinutes))
      {
        HandleTimeout(filterContext, rememberMe);
        return;
      }

      // Update last activity time.
      session[LastActivityKey] = DateTime.UtcNow;

      base.OnActionExecuting(filterContext);
    }

    private static void HandleTimeout(
        ActionExecutingContext filterContext,
        bool rememberMe)
    {
      var context = filterContext.HttpContext;

      string requestedUrl = context.Request.RawUrl;

      if (rememberMe)
      {
        // Redirect to Resume while retaining authentication.
        var urlHelper = new UrlHelper(filterContext.RequestContext);

        string resumeUrl = urlHelper.Action(
            "Resume",
            "Account",
            new { returnUrl = requestedUrl });

        filterContext.Result =
            new System.Web.Mvc.RedirectResult(resumeUrl);

        return;
      }

      SignOutAndRedirect(filterContext);
    }

    private static void SignOutAndRedirect(
        ActionExecutingContext filterContext)
    {
      var context = filterContext.HttpContext;

      context.GetOwinContext().Authentication.SignOut(
          DefaultAuthenticationTypes.ApplicationCookie);

      if (context.Session != null)
      {
        context.Session.Remove(LastActivityKey);
        context.Session.Remove(RememberMeKey);
      }

      filterContext.Result =
          new System.Web.Mvc.RedirectResult(
              VirtualPathUtility.ToAbsolute(
                  "~/Account/Login?reason=timeout"));
    }
  }

}
