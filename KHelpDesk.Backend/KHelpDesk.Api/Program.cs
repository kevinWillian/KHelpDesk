using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using KHelpDesk.Api.Middlewares;
using KHelpDesk.Application.Security;
using KHelpDesk.Application.Services;
using KHelpDesk.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using KHelpDesk.Api.Hubs;

using Serilog;
using Serilog.Events;
using KHelpDesk.Api.Services;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information() // Captura tudo (incluindo SQL do EF Core)
    .WriteTo.Console(restrictedToMinimumLevel: LogEventLevel.Warning) // Console fica limpo (só avisos/erros)
    .WriteTo.File(
        path: "Logs/khelpdesk-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 7,
        shared: true,
        flushToDiskInterval: TimeSpan.FromSeconds(1) // Arquivo recebe 100% dos logs (SQL + HTTP) ao vivo
    )
    .CreateLogger();

try
{
    builder.Host.UseSerilog();

    // Banco de Dados
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

    // Serviços de Segurança e Aplicação
    builder.Services.AddSingleton<AesEncryptionService>();
    builder.Services.AddSingleton<TotpService>();
    builder.Services.AddSingleton<OnlineUsersTracker>();
    builder.Services.AddScoped<AuthService>();
    builder.Services.AddScoped<ChamadoService>();
    builder.Services.AddScoped<ChatPessoaService>();

    // Dicionário Global de Erros (RFC 7807 / SafeErrorResponse)
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
    builder.Services.AddProblemDetails();

    // Rate Limiting no Login (10 tentativas/min por IP)
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy("login-limit", httpContext =>
        {
            var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: clientIp,
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    Window = TimeSpan.FromMinutes(1),
                    PermitLimit = 10,
                    QueueLimit = 0
                });
        });
    });

    // Autenticação JWT
    var jwtKey = builder.Configuration["Jwt:Key"];
    if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
        throw new InvalidOperationException("A chave 'Jwt:Key' deve estar configurada com pelo menos 32 bytes.");

    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = builder.Configuration["Jwt:Issuer"],
                ValidAudience = builder.Configuration["Jwt:Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    var accessToken = context.Request.Query["access_token"];
                    var path = context.HttpContext.Request.Path;
                    if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/chat"))
                    {
                        context.Token = accessToken;
                    }
                    return Task.CompletedTask;
                }
            };
        });

    builder.Services.AddAuthorization();
    builder.Services.AddControllers();
    builder.Services.AddSignalR();

    // CORS para o Angular
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AngularDev", policy =>
            policy.WithOrigins("http://localhost:4200")
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials());
    });

    var app = builder.Build();

    app.UseExceptionHandler();
    app.UseCors("AngularDev");
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseMiddleware<UsuarioStatusMiddleware>();
    app.UseAuthorization();

    app.MapControllers();
    app.MapHub<ChatHub>("/hubs/chat");

    // Aplica Migrations e Seed inicial
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await DbSeeder.SeedAsync(db);
    }

    app.Run();
}
finally
{
    Log.CloseAndFlush();
}