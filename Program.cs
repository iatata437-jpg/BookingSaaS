using BookingSaaS.Data;
using BookingSaaS.Models;
using BookingSaaS.Models.DTOs; // для BookingDto
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// ================= DATABASE =================
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ================= JSON OPTIONS =================
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// ================= JWT CONFIG =================
var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new Exception("JWT Key is missing");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "BookingSaaS";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "BookingSaaSUsers";
var jwtExpiresMinutes = double.Parse(builder.Configuration["Jwt:ExpiresInMinutes"] ?? "60");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.Zero
    };
});

// ================= AUTHORIZATION =================
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole(UserRole.Admin.ToString()));
});

// ================= CORS =================
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// ================= SWAGGER =================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "BookingSaaS API",
        Version = "v1"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Вставь сюда ТОЛЬКО токен без слова Bearer"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ================= PIPELINE =================
app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("AllowAll");

app.UseAuthentication();
app.UseAuthorization();

// ================= REGISTER =================
app.MapPost("/register", async (AppDbContext db, UserRequest request) =>
{
    if (await db.Users.AnyAsync(x => x.Email == request.Email))
        return Results.BadRequest(new { message = "User already exists" });

    var user = new User
    {
        Email = request.Email,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
        Role = request.Role
    };

    db.Users.Add(user);
    await db.SaveChangesAsync();

    return Results.Ok(new { message = "User created", role = user.Role.ToString() });
});

// ================= LOGIN =================
app.MapPost("/login", async (AppDbContext db, LoginRequest request) =>
{
    var user = await db.Users.FirstOrDefaultAsync(x => x.Email == request.Email);
    if (user == null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        return Results.Unauthorized();

    var claims = new[]
    {
        new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Role, user.Role.ToString())
    };

    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
    var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var accessToken = new JwtSecurityToken(
        issuer: jwtIssuer,
        audience: jwtAudience,
        claims: claims,
        expires: DateTime.UtcNow.AddMinutes(jwtExpiresMinutes),
        signingCredentials: creds
    );

    var accessTokenString = new JwtSecurityTokenHandler().WriteToken(accessToken);

    var refreshToken = new RefreshToken
    {
        Token = Guid.NewGuid().ToString(),
        UserId = user.Id,
        ExpiryDate = DateTime.UtcNow.AddDays(7),
        IsRevoked = false
    };

    db.RefreshTokens.Add(refreshToken);
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        accessToken = accessTokenString,
        refreshToken = refreshToken.Token,
        role = user.Role.ToString()
    });
});

// ================= REFRESH TOKEN =================
app.MapPost("/refresh", async (AppDbContext db, string refreshToken) =>
{
    var token = await db.RefreshTokens
        .Include(r => r.User)
        .FirstOrDefaultAsync(x => x.Token == refreshToken);

    if (token == null || token.IsRevoked || token.ExpiryDate < DateTime.UtcNow)
        return Results.Unauthorized();

    var user = token.User;

    var claims = new[]
    {
        new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Role, user.Role.ToString())
    };

    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
    var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var newAccessToken = new JwtSecurityToken(
        issuer: jwtIssuer,
        audience: jwtAudience,
        claims: claims,
        expires: DateTime.UtcNow.AddMinutes(jwtExpiresMinutes),
        signingCredentials: creds
    );

    var newAccessTokenString = new JwtSecurityTokenHandler().WriteToken(newAccessToken);

    return Results.Ok(new { accessToken = newAccessTokenString });
});

// ================= PROFILE =================
app.MapGet("/profile", async (AppDbContext db, ClaimsPrincipal user) =>
{
    var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
        return Results.Unauthorized();

    var u = await db.Users.FindAsync(userId);
    if (u == null)
        return Results.NotFound();

    return Results.Ok(new { Id = u.Id, Email = u.Email, Role = u.Role.ToString() });
}).RequireAuthorization();

// ================= ADMIN USERS =================
app.MapGet("/admin/users", async (AppDbContext db) =>
{
    var users = await db.Users
        .Select(u => new { u.Id, u.Email, Role = u.Role.ToString() })
        .ToListAsync();

    return Results.Ok(users);
}).RequireAuthorization("AdminOnly");

// ================= ROOMS =================
app.MapGet("/rooms", async (AppDbContext db) => await db.Rooms.ToListAsync());
app.MapGet("/rooms/{id}", async (AppDbContext db, int id) =>
{
    var room = await db.Rooms.FindAsync(id);
    return room is null ? Results.NotFound() : Results.Ok(room);
});
app.MapPost("/rooms", async (AppDbContext db, Room room) =>
{
    db.Rooms.Add(room);
    await db.SaveChangesAsync();
    return Results.Created($"/rooms/{room.Id}", room);
}).RequireAuthorization("AdminOnly");
app.MapPut("/rooms/{id}", async (AppDbContext db, int id, Room updated) =>
{
    var room = await db.Rooms.FindAsync(id);
    if (room is null) return Results.NotFound();

    room.Name = updated.Name;
    room.Capacity = updated.Capacity;
    room.PricePerNight = updated.PricePerNight;

    await db.SaveChangesAsync();
    return Results.Ok(room);
}).RequireAuthorization("AdminOnly");
app.MapDelete("/rooms/{id}", async (AppDbContext db, int id) =>
{
    var room = await db.Rooms.FindAsync(id);
    if (room is null) return Results.NotFound();

    db.Rooms.Remove(room);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization("AdminOnly");

// ================= SERVICES =================
app.MapGet("/services", async (AppDbContext db) => await db.Services.ToListAsync());
app.MapPost("/services", async (AppDbContext db, Service service) =>
{
    db.Services.Add(service);
    await db.SaveChangesAsync();
    return Results.Created($"/services/{service.Id}", service);
}).RequireAuthorization("AdminOnly");
app.MapPut("/services/{id}", async (AppDbContext db, int id, Service updated) =>
{
    var service = await db.Services.FindAsync(id);
    if (service is null) return Results.NotFound();

    service.Name = updated.Name;
    service.Price = updated.Price;

    await db.SaveChangesAsync();
    return Results.Ok(service);
}).RequireAuthorization("AdminOnly");
app.MapDelete("/services/{id}", async (AppDbContext db, int id) =>
{
    var service = await db.Services.FindAsync(id);
    if (service is null) return Results.NotFound();

    db.Services.Remove(service);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization("AdminOnly");

// ================= BOOKINGS =================
app.MapGet("/bookings", async (AppDbContext db) =>
{
    var bookings = await db.Bookings
        .Include(b => b.Room)
        .Include(b => b.User)
        .Include(b => b.Services)
        .Select(b => new BookingDto
        {
            Id = b.Id,
            RoomId = b.RoomId,
            RoomName = b.Room != null ? b.Room.Name : null,
            UserId = b.UserId,
            UserEmail = b.User != null ? b.User.Email : null, // исправлено
            StartTime = b.StartTime,
            EndTime = b.EndTime,
            Services = b.Services.Select(s => s.Name).ToList()
        })
        .ToListAsync();

    return Results.Ok(bookings);
}).RequireAuthorization();

app.MapPost("/bookings", async (AppDbContext db, ClaimsPrincipal userClaims, Booking booking) =>
{
    var userIdClaim = userClaims.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out var userId))
        return Results.Unauthorized();

    var roomExists = await db.Rooms.AnyAsync(r => r.Id == booking.RoomId);
    if (!roomExists) return Results.BadRequest("Room does not exist");

    booking.UserId = userId;

    booking.StartTime = booking.StartTime.ToUniversalTime();
    booking.EndTime = booking.EndTime.ToUniversalTime();

    db.Bookings.Add(booking);
    await db.SaveChangesAsync();

    var bookingDto = new BookingDto
    {
        Id = booking.Id,
        RoomId = booking.RoomId,
        RoomName = (await db.Rooms.FindAsync(booking.RoomId))?.Name,
        UserId = booking.UserId,
        UserEmail = (await db.Users.FindAsync(booking.UserId))?.Email, // исправлено
        StartTime = booking.StartTime,
        EndTime = booking.EndTime,
        Services = booking.Services.Select(s => s.Name).ToList()
    };

    return Results.Created($"/bookings/{booking.Id}", bookingDto);
}).RequireAuthorization();

app.MapDelete("/bookings/{id}", async (AppDbContext db, int id) =>
{
    var booking = await db.Bookings.FindAsync(id);
    if (booking is null) return Results.NotFound();

    db.Bookings.Remove(booking);
    await db.SaveChangesAsync();

    return Results.NoContent();
}).RequireAuthorization();

app.Run("http://localhost:6444");