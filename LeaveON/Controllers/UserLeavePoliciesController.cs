using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;
using System.Net;
using System.Web;
using System.Web.Mvc;
using Repository.Models;
using System.IO;
using LeaveON.Models;
using Microsoft.AspNet.Identity;
using LMS.Constants;
using LeaveON.UtilityClasses;

namespace LeaveON.Controllers
{


  public class UserLeavePoliciesController : Controller
  {
    private LeaveONEntities db = new LeaveONEntities();

    // GET: UserLeavePolicies
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Index()
    {
      //var userLeavePolicies = db.UserLeavePolicies.Include(u => u.AspNetUser);
      var userLeavePolicies = db.UserLeavePolicies;
      return View(await userLeavePolicies.ToListAsync());
    }

    [Authorize(Roles = "Admin")]
    public void ResetLeavePolicyValues(decimal id)
    {
      using (LeaveONEntities dbcontext = new LeaveONEntities())
      {
        var policy = db.UserLeavePolicies.FirstOrDefault(k=>k.Id==id);
        if(policy != null)
        {
          var detail = policy.UserLeavePolicyDetails.ToList();
          foreach (UserLeavePolicyDetail userLeavePolicyDetail in detail)
          {
            List<LeaveBalance> leaveBalances = dbcontext.LeaveBalances.Where(x => x.UserLeavePolicyId == userLeavePolicyDetail.UserLeavePolicyId && x.LeaveTypeId == userLeavePolicyDetail.LeaveTypeId).ToList<LeaveBalance>();

            foreach (LeaveBalance leaveBalance in leaveBalances)
            {
              if (leaveBalance is null) continue;
              leaveBalance.Balance = userLeavePolicyDetail.Allowed;
              leaveBalance.Taken = 0;
              dbcontext.Entry(leaveBalance).Property(x => x.Balance).IsModified = true;
              dbcontext.Entry(leaveBalance).Property(x => x.Taken).IsModified = true;
            }
          }
          dbcontext.SaveChanges();
        }
      }  
      
    }
      // GET: UserLeavePolicies/Details/5
      [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Details(decimal id)
    {
      if (id == null)
      {
        return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
      }
      UserLeavePolicy userLeavePolicy = await db.UserLeavePolicies.FindAsync(id);
      if (userLeavePolicy == null)
      {
        return HttpNotFound();
      }
      return View(userLeavePolicy);
    }
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public ActionResult AddNewRow(string IndexId)
    {
      ViewBag.LeaveTypes = new SelectList(db.LeaveTypes.Where(x => x.Id != Consts.CompensatoryLeaveTypeId), "Id", "Name");
      ViewBag.Caller = "Policy";
      return PartialView("_newRow", IndexId);
    }
    // GET: UserLeavePolicies/Create
    [Authorize(Roles = "Admin")]
    public ActionResult Create()
    {
      ViewBag.Employees = new SelectList(db.AspNetUsers.OrderBy(i => i.UserName), "Id", "UserName");
      //ViewBag.LeaveTypes = new SelectList(db.LeaveTypes, "Id", "Name");
      ViewBag.Departments = new SelectList(db.CountryNames, "Name", "Name");
      List<SelectListItem> AgreementTypes = new List<SelectListItem>()
      {
          new SelectListItem{Text = "Fiscal year", Value = "1"},
          new SelectListItem{Text = "Calender year", Value = "2"},
          new SelectListItem{Text = "Contract year", Value = "3"},
      };
      ViewBag.AgreementTypes = AgreementTypes;

      UserLeavePolicyViewModel userLeavePolicyViewModel = new UserLeavePolicyViewModel();
      return View(userLeavePolicyViewModel);
      //return View();
    }

    // POST: UserLeavePolicies/Create
    // To protect from overposting attacks, please enable the specific properties you want to bind to, for 
    // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> Create([Bind(Prefix = "UserLeavePolicy", Include = "Id,UserId,Description,WeeklyOffDays,AgreementType,FiscalYearStart,FiscalYearEnd,FiscalYearPeriod,Remarks,DepartmentPolicy,CountryId")] UserLeavePolicy userLeavePolicy,
      [Bind(Prefix = "UserLeavePolicyDetail", Include = "LeaveTypeId,Allowed")] List<UserLeavePolicyDetail> userLeavePolicyDetail,
      [Bind(Prefix = "AnnualOffDay", Include = "OffDay,Description")] List<AnnualOffDay> AnnualOffDays, string[] Departments, string[] Employees, string PolicyFor)
    {
      int maxId = db.UserLeavePolicies.DefaultIfEmpty().Max(p => p == null ? 0 : p.Id);
      userLeavePolicy.WeeklyOffDays = userLeavePolicy.WeeklyOffDays;//"6,0";
      userLeavePolicy.Id = maxId;
      userLeavePolicy.CountryId = 5;//from which user is Login. but admin who can view all coutries there we have to user a list of country so that he choose a country
      //userLeavePolicy.AnnualOffDays = string.Join(",", AnnualOffDays);
      userLeavePolicy.DepartmentPolicy = (PolicyFor == "1") ? true : false;

      

      userLeavePolicy.AnnualOffDays = AnnualOffDays;

      foreach (UserLeavePolicyDetail item in userLeavePolicyDetail.ToList<UserLeavePolicyDetail>())
      {
        if (item.Allowed == null)
        {
          //userLeavePolicyDetail.Remove(item);
          item.Allowed = 0;
        }
      }
      userLeavePolicy.UserLeavePolicyDetails = userLeavePolicyDetail;



      if (ModelState.IsValid)
      {
        db.UserLeavePolicies.Add(userLeavePolicy);
        if (PolicyFor == "1")//department
        {
          //int[] DepartmentsList = Array.ConvertAll(Departments, int.Parse);

          CountryName dep;
          foreach (string itm in Departments)
          {
            dep = db.CountryNames.FirstOrDefault(x => x.Name == itm);
            foreach (AspNetUser user in dep.AspNetUsers)
            {
              user.UserLeavePolicyId = userLeavePolicy.Id;
              db.AspNetUsers.Attach(user);
              db.Entry(user).Property(x => x.UserLeavePolicyId).IsModified = true;
            }
          }
        }
        else
        {
          AspNetUser user;
          foreach (string empId in Employees)
          {
            user = db.AspNetUsers.FirstOrDefault(x => x.Id == empId);
            user.UserLeavePolicyId = userLeavePolicy.Id;
            db.AspNetUsers.Attach(user);
            db.Entry(user).Property(x => x.UserLeavePolicyId).IsModified = true;

          }
        }
        await db.SaveChangesAsync();
        return RedirectToAction("Index");
      }

      //ViewBag.UserId = new SelectList(db.AspNetUsers, "Id", "Hometown", userLeavePolicy.UserId);
      return View(userLeavePolicy);
    }

    [HttpPost]
  
    public async Task<ActionResult> CheckCountryUserAssingedPolicy(List<string> countries,Int32? policyID)
    {
      if (ModelState.IsValid)
      {
        var userlist = db.AspNetUsers
            .Where(k => countries.Any(j => j.ToString() == k.CntryName)  && k.UserLeavePolicyId != policyID) 
            .ToList();

        var user = userlist
            .Where(k => k.IsActive == true && k.IsDeleted != true)
            .GroupBy(k => new { k.UserLeavePolicyId, k.CntryName })
            .Select(g => new
            {
              g.Key.UserLeavePolicyId,
              g.Key.CntryName
            })
            .ToList();

        return Json(new
        {
          success = true,
          data = user
        });
      }

      return Json(new
      {
        success = false,
        message = "Invalid Model State"
      });
    }

     

    // GET: UserLeavePolicies/Edit/5
    [Authorize(Roles = "Admin,Manager,User")]
    public async Task<ActionResult> Edit(decimal id, string Caller, string leaveUserId = "UserLeavePolicy", bool? IsUserDetail=false)
    {
      try
      {

        ViewBag.Employees = new SelectList(db.AspNetUsers.OrderBy(i => i.UserName), "Id", "UserName");
        ViewBag.Departments = new SelectList(db.CountryNames, "Name", "Name");
        //always remember viewbag name should not be as model name. other wise probelm. if same multilist will not show selected values

        UserLeavePolicyViewModel userLeavePolicyViewModel = new UserLeavePolicyViewModel();
        UserLeavePolicy userLeavePolicy = await db.UserLeavePolicies.FindAsync(id);
        List<LeaveType> custLeaveTypes;

        if (leaveUserId == "UserLeavePolicy")
        {
          custLeaveTypes = db.LeaveTypes.Where(x => x.Id != Consts.CompensatoryLeaveTypeId).ToList();
        }
        else
        {
          custLeaveTypes = Utility.LeaveTypesBasedOnGender(leaveUserId).Where(x => x.Id != Consts.CompensatoryLeaveTypeId).ToList();
        }

        ViewBag.LeaveTypes = new SelectList(custLeaveTypes, "Id", "Name");
        var userLeavePolicyDetailsForCasualLeave = db.UserLeavePolicyDetails.FirstOrDefault(x => x.UserLeavePolicyId == userLeavePolicy.Id && x.LeaveTypeId == 1);
        userLeavePolicyViewModel.userLeavePolicy = userLeavePolicy;
        var leaveBalance = db.LeaveBalances.FirstOrDefault(x => x.LeaveTypeId == 1 && x.UserId == leaveUserId && x.UserLeavePolicyId == userLeavePolicy.Id);
        if (leaveBalance == null)
        {
          // If the leave balance doesn't exist, create a new entry
          leaveBalance = new LeaveBalance
          {
            LeaveTypeId = 1,
            UserId = leaveUserId,
            Taken = 0,
            Balance = userLeavePolicyDetailsForCasualLeave !=null ? userLeavePolicyDetailsForCasualLeave.Allowed : 0,
            UserLeavePolicyId = userLeavePolicyViewModel.userLeavePolicy.Id,
          };
          db.LeaveBalances.Add(leaveBalance);
        }

        ///var compensatoryBalance = db.LeaveBalances.FirstOrDefault(x => x.LeaveTypeId == LMS.Constants.Consts.CompensatoryLeaveTypeId && x.UserId == leaveUserId && x.UserLeavePolicyId == userLeavePolicy.Id);

        //// Now proceed with your logic for calculating additional days taken
        //int existingTaken = (int)leaveBalance.Taken;
        //int additionalDaysTaken = Utility.GetAdditionalCasualLeaveCountFromShortLeave(leaveUserId, existingTaken);

        //// Adjust the balance accordingly
        //if (additionalDaysTaken > 0)
        //{
        //  leaveBalance.Taken += additionalDaysTaken;
        //  leaveBalance.Balance -= additionalDaysTaken;

        //  // Save changes to the database
        //  await db.SaveChangesAsync();
        //}

        //userLeavePolicy.LeaveBalances.Add(new LeaveBalance { Taken = Utility.GetCasualLeaveCountFromShortLeave(leaveUserId), UserId = leaveUserId, LeaveTypeId = Consts.CasualShortLeaveTypeId });

        userLeavePolicyViewModel.userLeavePolicyDetail = userLeavePolicy.UserLeavePolicyDetails.AsQueryable<UserLeavePolicyDetail>();

        string userId = string.Empty;
        if(IsUserDetail==true)
        {
          userId = leaveUserId;
        }
        else
        {
          userId = User.Identity.GetUserId();
        }
          
        AspNetUser currentUser = await db.AspNetUsers.FindAsync(userId);

        var userPolicy = db.UserLeavePolicies.FirstOrDefault(x => x.Id == userLeavePolicy.Id);
        var joiningDate = currentUser.JoiningDate;
          if (joiningDate.HasValue && joiningDate > userPolicy.FiscalYearStart && Caller != "UserLeavePolicy")
          {
            int joiningYear = joiningDate.Value.Year;
            int joiningMonth = joiningDate.Value.Month;
            int workedMonths = ((userPolicy.FiscalYearEnd.Value.Year - joiningYear) * 12)
                               + userPolicy.FiscalYearEnd.Value.Month - joiningMonth + 1;


          int? assignedLeaveQuota = currentUser.UserLeavePolicyId != null
         ? db.UserLeavePolicyDetails
             .Where(lb => lb.UserLeavePolicyId == currentUser.UserLeavePolicyId &&
                          (lb.LeaveTypeId == 1 || lb.LeaveTypeId == 2))
             .Select(lb => (int?)lb.Allowed)
             .Sum() ?? 0
         : 0;

          double prorated = (workedMonths / 12.0) * (assignedLeaveQuota ?? 0);

          int finalProrated = prorated % 1 >= 0.5
              ? (int)Math.Ceiling(prorated)
              : (int)Math.Floor(prorated);

          // Split the prorated value into casual and annual
          int half = finalProrated / 2;
          int casualLeave = half + (finalProrated % 2 != 0 ? 1 : 0);
          int annualLeave = half;


          // Update for each leave type (casual = 1, annual = 2)
          foreach (var detail in userLeavePolicyViewModel.userLeavePolicyDetail
                                 .Where(x => x.LeaveTypeId == 1 || x.LeaveTypeId == 2))
            {


            // Assign prorated values to Casual and Annual leaves
            if (detail.LeaveTypeId == 1) 
            {
              detail.Allowed = casualLeave;
            }
            else if (detail.LeaveTypeId == 2) 
            {
              detail.Allowed = annualLeave;
            }

            //var leaveBalanceExist = userLeavePolicy.LeaveBalances.FirstOrDefault(x => x.LeaveTypeId == 1 && x.UserId == currentUser.Id);
            //if(leaveBalanceExist.Taken != 0)
            //{
            //  continue;
            //} else 
            {
              var balance = userLeavePolicy.LeaveBalances.FirstOrDefault(x =>
                x.UserId == currentUser.Id && x.LeaveTypeId == detail.LeaveTypeId);

              //if (balance != null)
              //  balance.Balance = finalProrated;
              //if (balance != null && (balance.Taken == 0 || balance.Taken == null))
              if (balance != null)
              {
                // Update balance as Allowed - Taken
                decimal taken = balance.Taken ?? 0;
                balance.Balance = detail.Allowed - taken;

                // In case Allowed was never updated in DB
                balance.UserLeavePolicyId = userLeavePolicy.Id;
              }
              else
              {
                // Create new balance entry if it doesn't exist
                int taken = 0;
                userLeavePolicy.LeaveBalances.Add(new LeaveBalance
                {
                  UserId = currentUser.Id,
                  LeaveTypeId = detail.LeaveTypeId,
                  Taken = taken,
                  Balance = detail.Allowed - taken,
                  UserLeavePolicyId = userLeavePolicy.Id
                });
              }

            }

            }
          }

        userLeavePolicyViewModel.countries = db.CountryNames;//.Where(x => x.CountryId == 1).AsQueryable<Department>();//TODO Convert 1 to current user country variable
                                                             //userLeavePolicyViewModel.departments= depFilterd;
        userLeavePolicyViewModel.annualOffDays = db.AnnualOffDays.Where(x => x.UserLeavePolicyId == userLeavePolicy.Id).AsQueryable();

        IQueryable<AspNetUser> usersFilterd = db.AspNetUsers.Where(x => x.UserLeavePolicyId == id);


        //foreach (AspNetUser usr in usersFilterd)
        //{
        //  //depFilterd = db.Departments.Where(x => x.Id == usr.DepartmentId).Distinct<Department>().ToList<Department>();
        //}
        //List<int> SelectedDeps = new List<int>(new int[] { 1,2 });
        List<string> SelectedDeps = new List<string>();
        List<string> SelectedEmps = new List<string>();
        SelectedDeps = usersFilterd.Select(p => p.CntryName).Distinct<string>().ToList<string>();
        SelectedEmps = usersFilterd.Select(p => p.Id).Distinct<string>().ToList<string>();

        ViewBag.SelectedDepartments = SelectedDeps;
        ViewBag.SelectedEmployees = SelectedEmps;

        if (userLeavePolicy.DepartmentPolicy == true)
        {
          ViewBag.DepStatus = true;
          ViewBag.EmpStatus = false;
        }
        else
        {
          ViewBag.DepStatus = false;
          ViewBag.EmpStatus = true;
        }


        List<SelectListItem> WeekSelectList = new List<SelectListItem>()
      {

          new SelectListItem{Text = "Saturday", Value = "6"},
          new SelectListItem{Text = "Sunday", Value = "0"},
          new SelectListItem{Text = "Monday", Value = "1"},
          new SelectListItem{Text = "Tuesday", Value = "2"},
          new SelectListItem{Text = "Wednesday", Value = "3"},
          new SelectListItem{Text = "Thursday", Value = "4"},
          new SelectListItem{Text = "Friday", Value = "5"}
      };

        ViewBag.WeeklyOffDays = WeekSelectList;

        List<SelectListItem> AgreementTypes = new List<SelectListItem>()
      {
          new SelectListItem{Text = "Fiscal year", Value = "1"},
          new SelectListItem{Text = "Calender year", Value = "2"},
          new SelectListItem{Text = "Contract year", Value = "3"},
      };

        ViewBag.AgreementTypes = AgreementTypes;


        List<string> DaysSelected = new List<string>();
        if (userLeavePolicy.WeeklyOffDays != null)
        {
          foreach (string day in userLeavePolicy.WeeklyOffDays.Split(','))
          {
            //int intDay = int.Parse(day);
            DaysSelected.Add(day);
            //DaysSelected.Add()
          }
        }
        ViewBag.DaysSelected = DaysSelected;
        //List<AnnualOffDay> AnnualOffDaysList = new List<AnnualOffDay>();
        //int cntr = 0;

        //foreach (string day in userLeavePolicy.AnnualOffDays.Split(','))
        //{
        //  cntr += 1;
        //  AnnualOffDaysList.Add(new AnnualOffDay { Id = cntr, OffDay = day, Description = "" });
        //}

        //ViewBag.AnnualLeaves = userLeavePolicy.AnnualOffDays;//AnnualOffDaysList;

        if (userLeavePolicy == null)
        {
          return HttpNotFound();
        }
        //ViewBag.UserId = new SelectList(db.AspNetUsers, "Id", "Hometown", userLeavePolicy.UserId);
        //return View(userLeavePolicy);



        //return PartialView("_newRow", IndexId); //for ref only

        if (Caller == "UserLeavePolicy")
        {
          ViewBag.Caller = "Policy";
          return View(userLeavePolicyViewModel); //orginal
        }
        else
        {
          //string CurrentLoginUserId = User.Identity.GetUserId();
          ViewBag.LeaveUserId = leaveUserId;
          ViewBag.CompensatoryLeaveBalance = db.LeaveBalances.FirstOrDefault(x => x.LeaveTypeId == LMS.Constants.Consts.CompensatoryLeaveTypeId && x.UserId == leaveUserId  && x.UserLeavePolicyId==id);

          ViewBag.Caller = "Leave";
          ViewBag.IsUserDetail = IsUserDetail;

          return PartialView("_Summary", userLeavePolicyViewModel);
        }

        //switch (Caller)
        //{
        //  case "LeaveRequest"://Logged In User Id will be sent
        //    ViewBag.CompensatoryLeaveBalance = db.LeaveBalances.FirstOrDefault(x => x.LeaveTypeId == LMS.Constants.Consts.CompensatoryLeaveTypeId && x.UserId == leaveUserId);
        //    ViewBag.Caller = "True";
        //    return PartialView("_Edit", userLeavePolicyViewModel);
        //    //break;
        //  case "LeaveResponse"://Id of Leave Requested user will be sent
        //    string CurrentLoginUserId = User.Identity.GetUserId();
        //    ViewBag.CurrentLoginUserId = CurrentLoginUserId;
        //    ViewBag.CompensatoryLeaveBalance = db.LeaveBalances.FirstOrDefault(x => x.LeaveTypeId == LMS.Constants.Consts.CompensatoryLeaveTypeId && x.UserId == CurrentLoginUserId);
        //    ViewBag.Caller = "True";
        //    return PartialView("_Edit", userLeavePolicyViewModel);
        //    break;
        //  default://user leave policy screen
        //    ViewBag.Caller = "False";
        //    return View(userLeavePolicyViewModel); //orginal
        //    //break;
        //}
      }
      catch (Exception ex)
      {
        Console.WriteLine("exception occured", ex);
        throw (ex);
      }
    }
      

    // POST: UserLeavePolicies/Edit/5
    // To protect from overposting attacks, please enable the specific properties you want to bind to, for 
    // more details see https://go.microsoft.com/fwlink/?LinkId=317598.
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> Edit([Bind(Prefix = "UserLeavePolicy", Include = "Id,UserId,Description,WeeklyOffDays,AgreementType,FiscalYearStart,FiscalYearEnd,FiscalYearPeriod,Remarks,DepartmentPolicy,CountryId")] UserLeavePolicy userLeavePolicy,
      [Bind(Prefix = "UserLeavePolicyDetail", Include = "LeaveTypeId,Allowed")] List<UserLeavePolicyDetail> userLeavePolicyDetail, [Bind(Prefix = "AnnualOffDay", Include = "Id,OffDay,Description")] List<AnnualOffDay> AnnualOffDays, List<string> DepartmentList, List<string> EmployeeList, string PolicyFor)
    {

      //UserLeavePolicy userLeavePolicyOld = await db.UserLeavePolicies.FindAsync(userLeavePolicy.Id);
      //db.UserLeavePolicyDetails.RemoveRange(userLeavePolicyOld.UserLeavePolicyDetails);
      //await db.SaveChangesAsync();
      userLeavePolicy.WeeklyOffDays = userLeavePolicy.WeeklyOffDays;//"6,0";
      userLeavePolicy.CountryId = 5;//from which user is Login. but admin who can view all coutries there we have to user a list of country so that he choose a country
      //userLeavePolicy.AnnualOffDays = string.Join(",", AnnualOffDays);
      List<AnnualOffDay> oldAnnualOffs = db.AnnualOffDays.Where(x => x.UserLeavePolicyId == userLeavePolicy.Id).ToList();

      //foreach (AnnualOffDay oldOff in oldAnnualOffs)
      //{
      //  //db.Entry(oldOff).State = EntityState.Deleted;
      //  db.AnnualOffDays.Remove(oldOff);
      //  //db.AnnualOffDays.re
      //}

      db.AnnualOffDays.RemoveRange(oldAnnualOffs);
      db.SaveChanges();

      if (AnnualOffDays != null)
      {
        foreach (AnnualOffDay newOff in AnnualOffDays.ToList())
          newOff.UserLeavePolicyId = userLeavePolicy.Id;
        db.AnnualOffDays.AddRange(AnnualOffDays);

      }

      //bool abc = true;
      //if (PolicyFor == "1")
      //{
      //  userLeavePolicy.DepartmentPolicy= abc;
      //}
      //else
      //{
      //  userLeavePolicy.DepartmentPolicy = false;
      //}

      userLeavePolicy.DepartmentPolicy = (PolicyFor == "1") ? true : false;


      if (ModelState.IsValid)
      {
        if (PolicyFor == "1")//department
        {
          CountryName dep;
          IQueryable<AspNetUser> usersFilterd = db.AspNetUsers.Where(x => x.UserLeavePolicyId == userLeavePolicy.Id);
          List<string> oldDeps = new List<string>();
          oldDeps = usersFilterd.Select(p => p.CntryName).Distinct<string>().ToList<string>();

          foreach (string itm in oldDeps)//get all employees of the deps, selected from UI
          {
            
            // dep = db.CountryNames.FirstOrDefault(x => !String.IsNullOrEmpty(x.Name) && !String.IsNullOrEmpty(itm) && itm.ToLower().Contains(x.Name.ToLower()));
            if (!string.IsNullOrEmpty(itm))
           {
              dep = db.CountryNames.FirstOrDefault(x => x.Name == itm);
             
              if (dep != null)
              {
                var oldUsers = dep.AspNetUsers.Where(k => k.IsActive == true && k.IsDeleted != true);
                foreach (AspNetUser aspNetUser in oldUsers)
                {
                  aspNetUser.UserLeavePolicyId = null;
                  db.AspNetUsers.Attach(aspNetUser);
                  db.Entry(aspNetUser).Property(x => x.UserLeavePolicyId).IsModified = true;
                }
              }
          }
          }


          if (DepartmentList != null)
          {
            foreach (string itm in DepartmentList.ToList())//get all employees of the deps, selected from UI
            {
              dep = db.CountryNames.FirstOrDefault(x => x.Name == itm);
              var olddata = dep.AspNetUsers.Where(k => k.IsActive == true && k.IsDeleted != true  ).ToList();
              foreach (AspNetUser aspNetUser in olddata)
              {
                //EmployeeList.Add(aspNetUser.Id);
                aspNetUser.UserLeavePolicyId = userLeavePolicy.Id;
                db.AspNetUsers.Attach(aspNetUser);
                db.Entry(aspNetUser).Property(x => x.UserLeavePolicyId).IsModified = true;
              }
            }
          }
          await db.SaveChangesAsync();
        }
        else
        {
          AspNetUser user;

          IQueryable<AspNetUser> oldUsers = db.AspNetUsers.Where(x => x.UserLeavePolicyId == userLeavePolicy.Id);
          //List<int> oldDeps = new List<int>();
          //oldDeps = usersFilterd.Select(p => p.CountryId).Distinct<int>().ToList<int>();

          //foreach (int itm in oldDeps)//get all employees of the deps, selected from UI
          //{
          //  dep = db.Countries.FirstOrDefault(x => x.Id == itm);
          if (oldUsers != null && oldUsers.Count() > 0)
          {
            foreach (AspNetUser aspNetUser in oldUsers)
            {
              //EmployeeList.Add(aspNetUser.Id);
              aspNetUser.UserLeavePolicyId = null;
              db.AspNetUsers.Attach(aspNetUser);
              db.Entry(aspNetUser).Property(x => x.UserLeavePolicyId).IsModified = true;
            }
          }
          //}
          if (EmployeeList != null && EmployeeList.Count() > 0)
          {
            foreach (string userId in EmployeeList)
            {
              user = db.AspNetUsers.FirstOrDefault(x => x.Id == userId);
              user.UserLeavePolicyId = userLeavePolicy.Id;
              db.AspNetUsers.Attach(user);
              db.Entry(user).Property(x => x.UserLeavePolicyId).IsModified = true;
            }
          }
          await db.SaveChangesAsync();
        }

        foreach (UserLeavePolicyDetail item in userLeavePolicyDetail.ToList<UserLeavePolicyDetail>())
        {
          if (item.Allowed == null)
          {
            //userLeavePolicyDetail.Remove(item);
            item.Allowed = 0;

          }
          item.UserLeavePolicyId = userLeavePolicy.Id;
        }
        ///////////////To delete old leve policy detils. if we dont.... new lines will be added with old ones///////////
        IQueryable<UserLeavePolicyDetail> oldLPD = db.UserLeavePolicyDetails.AsQueryable().Where(x => x.UserLeavePolicyId == userLeavePolicy.Id);
        db.UserLeavePolicyDetails.RemoveRange(oldLPD);
        ///////////////
        db.Entry(userLeavePolicy).State = EntityState.Modified;
        db.UserLeavePolicyDetails.AddRange(userLeavePolicyDetail);


        if(await db.SaveChangesAsync()>0)
        {
          TempData["success"] = "Record has benn updated successfully.";
        }
        else
        {
          TempData["error"] = "There is a problem to update the record.";
        }

        await Utility.AdjustLeaveBalance(userLeavePolicy.Id);
        return RedirectToAction("Index");
      }
      //ViewBag.UserId = new SelectList(db.AspNetUsers, "Id", "Hometown", userLeavePolicy.UserId);
      return View(userLeavePolicy);
    }
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public ActionResult UploadFiles()
    {
      if (Request.Files.Count > 0)
      {
        try
        {
          HttpFileCollectionBase postedFiles = Request.Files;
          HttpPostedFileBase postedFile = postedFiles[0];
          List<AnnualOffDay> annualLeaves = new List<AnnualOffDay>();
          string filePath = string.Empty;
          if (postedFile != null)
          {
            string path = Server.MapPath("~/Uploads/");
            if (!Directory.Exists(path))
            {
              Directory.CreateDirectory(path);
            }

            filePath = path + Path.GetFileName(postedFile.FileName);
            string extension = Path.GetExtension(postedFile.FileName);
            postedFile.SaveAs(filePath);

            //Read the contents of CSV file.
            string csvData = System.IO.File.ReadAllText(filePath);
            int cntr = 0;

            //Execute a loop over the rows.
            foreach (string row in csvData.Split('\n'))
            {
              cntr += 1;
              if (!string.IsNullOrEmpty(row) && cntr > 1)
              {
                annualLeaves.Add(new AnnualOffDay
                {
                  //Id = Convert.ToInt32(row.Split(',')[0]),
                  OffDay = DateTime.Parse(row.Split(',')[0]),
                  Description = row.Split(',')[1]
                });
              }
            }
          }


          //for (int i = 0; i < files.Count; i++)
          //{
          //  string path = AppDomain.CurrentDomain.BaseDirectory + "Uploads/";
          //  string filename = Path.GetFileName(Request.Files[i].FileName);

          //  HttpPostedFileBase file = files[i];
          //  string fname;
          //  if (Request.Browser.Browser.ToUpper() == "IE" || Request.Browser.Browser.ToUpper() == "INTERNETEXPLORER")
          //  {
          //    string[] testfiles = file.FileName.Split(new char[] { '\\' });
          //    fname = testfiles[testfiles.Length - 1];
          //  }
          //  else
          //  {
          //    fname = file.FileName;
          //  }

          //  fname = Path.Combine(Server.MapPath("~/Uploads/"), fname);
          //  file.SaveAs(fname);
          //}

          //return Json("File Uploaded Successfully!");
          //ViewBag.AnnualLeaves = annualLeaves.OrderBy(i => i.Id).ToList();
          return PartialView("_DisplayAnnualLeaves", annualLeaves);
          //return PartialView("_DisplayAnnualLeaves");
        }
        catch (Exception ex)
        {
          return Json("Error occurred. Error details: " + ex.Message);
        }
      }
      else
      {
        return Json("No files selected.");
      }
    }

    // GET: UserLeavePolicies/Delete/5
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Delete(decimal id)
    {
      if (id == null)
      {
        return new HttpStatusCodeResult(HttpStatusCode.BadRequest);
      }
      UserLeavePolicy userLeavePolicy = await db.UserLeavePolicies.FindAsync(id);
      if (userLeavePolicy == null)
      {
        return HttpNotFound();
      }
      return View(userLeavePolicy);
    }

    // POST: UserLeavePolicies/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> DeleteConfirmed(decimal id)
    {
      UserLeavePolicy userLeavePolicy = await db.UserLeavePolicies.FindAsync(id);

      db.UserLeavePolicies.Remove(userLeavePolicy);
      await db.SaveChangesAsync();
      return RedirectToAction("Index");
    }

    protected override void Dispose(bool disposing)
    {
      if (disposing)
      {
        db.Dispose();
      }
      base.Dispose(disposing);
    }

  }
}
