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
}
