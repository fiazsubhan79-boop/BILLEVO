using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

public class DatabaseConnection
{
    public string ConnectionString { get; set; } =
        "Server=localhost;Database=Billevo;" +
        "Trusted_Connection=True;TrustServerCertificate=True;";

    public SqlConnection CreateConnection()
    {
        return new SqlConnection(ConnectionString);
    }

    public async Task CheckConnectionOnStartupAsync()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        Console.WriteLine("[DATABASE] Connected successfully.");
    }
}

public class Conn
{
    private readonly string connectionString =
        "Server=localhost;Database=Billevo;" +
        "Trusted_Connection=True;TrustServerCertificate=True;";

    public string ConnectionString => connectionString;

    public async Task CheckConnectionOnStartupAsync()
    {
        await using var connection =
            new SqlConnection(connectionString);

        await connection.OpenAsync();

        Console.WriteLine("[DATABASE] Connected successfully.");
    }
}
