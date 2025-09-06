using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ProcastiNope.Models;

public class UsageStats
{
    public float LastDayFocus { get; set; }
    public float LastWeekFocus { get; set; }
    public float LifeTimeFocus { get; set; }
    public string[] TopTimeWasters { get; set; }
    public string[] TopProductivity { get; set; }
    public int LastDayFocusTimeInSeconds { get; set; } 
    public int LastDayUnfocusTimeInSeconds { get; set; } 
}
