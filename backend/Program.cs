try
{
    Conn conn = new Conn();
    await conn.CheckConnectionOnStartupAsync();
}
catch (Exception ex)
{
    Console.WriteLine($"[DATABASE ERROR] {ex.Message}");
}
