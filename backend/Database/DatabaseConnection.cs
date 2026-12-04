using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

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
