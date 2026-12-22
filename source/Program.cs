using System;
using DuplicateFinder.UI;
using WUH.Shared;

namespace DuplicateFinder
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args) => UtilityForm.RunApp("Duplicate Finder", () => new MainForm(args));
    }
}
