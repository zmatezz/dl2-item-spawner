using System;
using System.Windows;

namespace DL2ItemSpawner
{
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.Run(new MainWindow());
        }
    }
}
