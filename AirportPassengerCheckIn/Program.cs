using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using log4net;

using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.Models.Identity;
using AirportPassengerCheckIn.Services.Registration.Interfaces;
using AirportPassengerCheckIn.Services.Registration;
using log4net.Config;
using AirportPassengerCheckIn.Logging;
using AirportPassengerCheckIn.Services.Booking;
using AirportPassengerCheckIn.Services.BoardingPass;
using AirportPassengerCheckIn.Services.BoardingPass.Interfaces;

namespace AirportPassengerCheckIn
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var logRepository = LogManager.GetRepository(
                System.Reflection.Assembly.GetEntryAssembly());
            XmlConfigurator.Configure(logRepository, new FileInfo("log4net.config"));

            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllersWithViews();
            builder.Services.AddDbContext<ApplicationDbContext>(options => 
                options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
            );

            builder.Services
                .AddIdentity<ApplicationUser, IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddDefaultTokenProviders();

            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            builder.Services.AddSingleton(TimeProvider.System);
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            builder.Services.AddScoped<IBoardingPassService, BoardingPassService>();
            builder.Services.AddSingleton<IBoardingPassGenerator, BoardingPassGenerator>();

            builder.Services.AddScoped<BookingNumberService>();
            builder.Services.AddScoped<BookingService>();
            builder.Services.AddScoped<IOnlineRegistrationService>(serviceProvider =>
                new OnlineRegistrationService(
                    serviceProvider.GetRequiredService<ApplicationDbContext>(),
                    serviceProvider.GetRequiredService<TimeProvider>(),
                    new AppLogger(typeof(OnlineRegistrationService))));

            builder.Services.AddScoped<IAirportRegistrationService>(serviceProvider =>
                new AirportRegistrationService(
                    serviceProvider.GetRequiredService<ApplicationDbContext>(),
                    serviceProvider.GetRequiredService<TimeProvider>(),
                    new AppLogger(typeof(AirportRegistrationService))));

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            using (var scope = app.Services.CreateScope())
            {
                var services = scope.ServiceProvider;

                var context = services.GetRequiredService<ApplicationDbContext>();

                var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
                var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
                var configuration = services.GetRequiredService<IConfiguration>();

                await IdentityInitializer.InitializeAsync(roleManager, userManager, configuration);
                if (app.Environment.IsDevelopment())
                {
                    await DbInitializer.InitializeAsync(context);
                    var email = configuration["Demo:PassengerEmail"];
                    if (!string.IsNullOrWhiteSpace(email))
                    {
                        var user = await userManager.FindByEmailAsync(email.Trim());
                        if (user != null && await userManager.IsInRoleAsync(user, "Passenger"))
                        {
                            var bookingService = services.GetRequiredService<BookingService>();
                            await DbInitializer.InitializeBookingsAsync(context, bookingService, user.Id, app.Logger);
                        }
                        else
                        {
                            app.Logger.LogWarning("Для Demo:PassengerEmail не найден пользователь с ролью Passenger.");
                        }
                    }
                }
            }

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.Run();
        }
    }
}
