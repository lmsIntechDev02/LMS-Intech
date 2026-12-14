using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace LeaveON.UtilityClasses
{
  public   class Constants
  {
    public static string FormatDate(DateTime date)
    {
      return string.Format(Constants.DateFormatMonthDayYear, date);
    }

    public static string DateFormatDayMonthYear = "{0:dd/MM/yyyy}";
    public static string DateFormatMonthDayYear = "{0:MM/dd/yyyy}";
  }
}
