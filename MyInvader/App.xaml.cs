namespace MyInvader
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();

            // Start on a simple main menu inside a NavigationPage
            MainPage = new NavigationPage(new MainPage());
        }
    }
}
