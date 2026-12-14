using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using LisDemo.Data;

namespace LisDemo
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static IServiceProvider Services { get; private set; } = null!;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            const string connstr = "Data Source=lis.db;Foreign Keys=True";

            await new DbInitializer(connstr).InitializeAsync();

            var services = new ServiceCollection();            
        }
    }

}
