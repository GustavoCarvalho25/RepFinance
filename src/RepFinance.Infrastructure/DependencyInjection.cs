using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RepFinance.Application.BankStatements;
using RepFinance.Application.Imports;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Infrastructure.BankStatements;
using RepFinance.Infrastructure.Identity;
using RepFinance.Infrastructure.Persistence;
using RepFinance.Infrastructure.Persistence.Repositories;
using RepFinance.Infrastructure.Spreadsheets;

namespace RepFinance.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString, Email.EmailOptions? email = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        // AddDbContext registers the context as Scoped: one instance per HTTP request.
        // (In RefactorScore repositories were Singletons, which is fine for MongoClient but would
        // share a single DbContext across all requests here.)
        services.AddDbContext<RepFinanceDbContext>(options => options.UseNpgsql(connectionString));

        // The keys that sign the sign-in cookie live in the database, so restarts and deploys keep people signed in
        services.AddDataProtection().PersistKeysToDbContext<RepFinanceDbContext>().SetApplicationName("divo");

        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<RepFinanceDbContext>());
        services.AddScoped<IBillingPeriodRepository, BillingPeriodRepository>();
        services.AddScoped<IResidentRepository, ResidentRepository>();
        services.AddScoped<IRoomRepository, RoomRepository>();
        services.AddScoped<IRecurringExpenseRepository, RecurringExpenseRepository>();
        services.AddScoped<IImportRuleRepository, ImportRuleRepository>();
        services.AddScoped<IHouseRepository, HouseRepository>();
        services.AddScoped<IResidentPurchaseRepository, ResidentPurchaseRepository>();

        // Accounts: ASP.NET Core Identity stored in this same database (hashing, lockout, security stamps).
        // The sign-in cookie itself is configured by the API.
        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddEntityFrameworkStores<RepFinanceDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders(); // password reset links

        // A reset link works for 2 hours
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));

        // Bank statement formats. The import service picks the first one that can read the uploaded file.
        services.AddSingleton<IBankStatementReader, ItauPdfStatementReader>();
        services.AddSingleton<IBankStatementReader, OfxStatementReader>();

        // E-mail: real SMTP when configured, otherwise the message goes to the log (development)
        if (!string.IsNullOrWhiteSpace(email?.Host))
            services.AddSingleton<RepFinance.Application.Common.IEmailSender>(new Email.SmtpEmailSender(email));
        else
            services.AddSingleton<RepFinance.Application.Common.IEmailSender, Email.LogEmailSender>();

        services.AddSingleton<ISpreadsheetReader, XlsxReader>();
        services.AddSingleton<RepFinance.Application.Exports.ISpreadsheetWriter, XlsxWriter>();

        return services;
    }
}
