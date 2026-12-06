namespace InnSide.Contracts;

/// <summary>
/// Well-known paths shared by the server and its clients.
/// </summary>
public static class ApiRoutes
{
    public const string ApiPrefix = "/api";
    public const string HubsPrefix = "/hubs";
    public const string Hub = HubsPrefix + "/innside";

    public static class Auth
    {
        public const string Prefix = ApiPrefix + "/auth";
        public const string Login = Prefix + "/login";
        public const string DemoLogin = Prefix + "/demo-login";
        public const string DemoAccounts = Prefix + "/demo-accounts";
        public const string Logout = Prefix + "/logout";
        public const string Me = Prefix + "/me";
    }

    public const string Departments = ApiPrefix + "/departments";
    public const string Locations = ApiPrefix + "/locations";

    public static class Requests
    {
        public const string Prefix = ApiPrefix + "/requests";

        /// <summary>The signed-in user's department queue: open, in progress, and done today.</summary>
        public const string Department = Prefix + "/department";

        /// <summary>Requests the signed-in user sent: open, in progress, and closed today.</summary>
        public const string Mine = Prefix + "/mine";

        public static string ByNumber(int number) => $"{Prefix}/{number}";

        public static string Claim(int number) => $"{ByNumber(number)}/claim";

        public static string Complete(int number) => $"{ByNumber(number)}/complete";

        public static string Cancel(int number) => $"{ByNumber(number)}/cancel";

        public static string Comments(int number) => $"{ByNumber(number)}/comments";
    }

    public static class Rooms
    {
        /// <summary>The room board: every room with its current status and latest update.</summary>
        public const string Prefix = ApiPrefix + "/rooms";

        /// <summary>A room with its recent updates.</summary>
        public static string ByNumber(string number) => $"{Prefix}/{Uri.EscapeDataString(number)}";

        /// <summary>Post a status, a note, or both.</summary>
        public static string Updates(string number) => $"{ByNumber(number)}/updates";
    }
}
