namespace Dbf2ClassGenerator
{
    internal class Logger
    {
        public static void Log(string level, string message)
        {
            var dateTime = DateTime.Now.ToString("dd MMM yyyy HH:mm:ss");
            var logEntry = $"{dateTime} {level.ToUpper().PadRight(5)} - {message}";
            Console.WriteLine(logEntry);
        }
    }
}