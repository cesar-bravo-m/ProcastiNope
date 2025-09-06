using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ProcastiNope.Models;

public class UsageRecord
{
    public string? MainProgramOpened { get; set; }
    public string? Description { get; set; }
    public string? Category { get; set; }
    public bool IsTheUserBeingProductive { get; set; }
    public override string ToString()
    {
        return $"Program: {MainProgramOpened ?? "N/A"}, " +
               $"Description: {Description ?? "N/A"}, " +
               $"Category: {Category ?? "N/A"}, " +
               $"Productive: {IsTheUserBeingProductive}";
    }
    public string ToCsv()
    {
        var program = MainProgramOpened?.Replace(",", "") ?? "N/A";
        var description = Description?.Replace(",", "") ?? "N/A";
        var category = Category?.Replace(",", "") ?? "N/A";
        var productive = IsTheUserBeingProductive.ToString();
        return $"{program},{description},{category},{productive}";
    }
}
