class Program
{
    public static IConfigurationRoot? Configuration { get; private set; } = null!;

    static void Main(string[] args)
    {
        try
        {
            IHost hostApp = CreateHostBuilder(args).UseConsoleLifetime().Build();
            hostApp.Run();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fatal error: {ex.Message}");
            Environment.Exit(1);
        }
    }

    private static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureLogging(AppLoggingConfiguration)
            .ConfigureServices(ConfigureServices);



    public static void AppLoggingConfiguration(HostBuilderContext context, ILoggingBuilder logging)
    {
        logging.ClearProviders();
        logging.AddDebug();
    }

    public static void ConfigureServices(HostBuilderContext hostContext, IServiceCollection services)
    {
        IHostEnvironment environment = hostContext.HostingEnvironment;

        IConfigurationBuilder configurationBuilder = new ConfigurationBuilder()
            .SetBasePath(environment.ContentRootPath)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"appsettings.{environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables();

        Configuration = configurationBuilder.Build();

        services.AddHostedServices(Configuration);
        services.AddSingletonServices(Configuration);
        services.AddTransientServices(Configuration);
    }
}