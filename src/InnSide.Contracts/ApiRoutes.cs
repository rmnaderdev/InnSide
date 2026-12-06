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

    /// <summary>Everyone at the property, for the new direct message picker.</summary>
    public const string People = ApiPrefix + "/people";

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
        /// <summary>The room board: every room with its latest update.</summary>
        public const string Prefix = ApiPrefix + "/rooms";

        /// <summary>A room by its number, e.g. "305", with its recent history.</summary>
        public static string ByNumber(string number) => $"{Prefix}/{Uri.EscapeDataString(number)}";

        public static string Updates(string number) => $"{ByNumber(number)}/updates";
    }

    public static class ShiftNotes
    {
        /// <summary>The shift log, newest first. Takes the filters in <c>ShiftNoteQuery</c>.</summary>
        public const string Prefix = ApiPrefix + "/shift-notes";

        /// <summary>Must-read notes the signed-in user still has to acknowledge.</summary>
        public const string MustRead = Prefix + "/must-read";

        public static string Acknowledge(Guid id) => $"{Prefix}/{id}/acknowledge";
    }

    public static class Conversations
    {
        /// <summary>The signed-in user's channels and direct messages, with unread counts.</summary>
        public const string Prefix = ApiPrefix + "/conversations";

        /// <summary>Starts a direct message with someone, or returns the one that already exists.</summary>
        public const string Direct = Prefix + "/direct";

        public static string ById(Guid id) => $"{Prefix}/{id}";

        /// <summary>GET a page of messages (before a message id), or POST a new one.</summary>
        public static string Messages(Guid id, Guid? before = null) =>
            before is { } cursor ? $"{ById(id)}/messages?before={cursor}" : $"{ById(id)}/messages";

        public static string Read(Guid id) => $"{ById(id)}/read";
    }
}
