using System.ComponentModel.DataAnnotations;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Middleware: logging + simple API key check
app.Use(async (context, next) =>
{
    Console.WriteLine($"[Request] {context.Request.Method} {context.Request.Path} from {context.Connection.RemoteIpAddress}");
    await next();
    Console.WriteLine($"[Response] {context.Response.StatusCode} for {context.Request.Method} {context.Request.Path}");
});

app.Use(async (context, next) =>
{
    if (!context.Request.Headers.TryGetValue("x-api-key", out var key) || key != "super-secret-key")
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Missing or invalid API key" });
        return;
    }
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

var users = new List<User>
{
    new User { Id = 1, Name = "Alice", Email = "alice@example.com", Age = 30 },
    new User { Id = 2, Name = "Bob", Email = "bob@example.com", Age = 25 }
};

int GetNextId() => users.Any() ? users.Max(u => u.Id) + 1 : 1;

RecordValidationResult ValidateUser(UserCreateDto dto)
{
    var errors = new List<string>();

    if (string.IsNullOrWhiteSpace(dto.Name))
        errors.Add("Name is required.");

    if (string.IsNullOrWhiteSpace(dto.Email) || !new EmailAddressAttribute().IsValid(dto.Email))
        errors.Add("Valid email is required.");

    if (dto.Age < 0 || dto.Age > 120)
        errors.Add("Age must be between 0 and 120.");

    return new RecordValidationResult(errors.Count == 0, errors);
}

app.MapGet("/users", () => Results.Ok(users));

app.MapGet("/users/{id:int}", (int id) =>
{
    var user = users.SingleOrDefault(u => u.Id == id);
    return user is null ? Results.NotFound(new { message = "User not found." }) : Results.Ok(user);
});

app.MapPost("/users", (UserCreateDto dto) =>
{
    var validation = ValidateUser(dto);
    if (!validation.IsValid)
        return Results.BadRequest(new { errors = validation.Errors });

    var user = new User
    {
        Id = GetNextId(),
        Name = dto.Name.Trim(),
        Email = dto.Email.Trim().ToLowerInvariant(),
        Age = dto.Age
    };

    users.Add(user);
    return Results.Created($"/users/{user.Id}", user);
});

app.MapPut("/users/{id:int}", (int id, UserCreateDto dto) =>
{
    var validation = ValidateUser(dto);
    if (!validation.IsValid)
        return Results.BadRequest(new { errors = validation.Errors });

    var existing = users.SingleOrDefault(u => u.Id == id);
    if (existing is null)
        return Results.NotFound(new { message = "User not found." });

    existing.Name = dto.Name.Trim();
    existing.Email = dto.Email.Trim().ToLowerInvariant();
    existing.Age = dto.Age;

    return Results.Ok(existing);
});

app.MapDelete("/users/{id:int}", (int id) =>
{
    var existing = users.SingleOrDefault(u => u.Id == id);
    if (existing is null)
        return Results.NotFound(new { message = "User not found." });

    users.Remove(existing);
    return Results.NoContent();
});

app.MapGet("/users/validate-email/{email}", (string email) =>
{
    var validEmail = new EmailAddressAttribute().IsValid(email);
    return Results.Ok(new { email, valid = validEmail });
});

app.Run();

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int Age { get; set; }
}

public class UserCreateDto
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int Age { get; set; }
}

public record RecordValidationResult(bool IsValid, IEnumerable<string> Errors);
