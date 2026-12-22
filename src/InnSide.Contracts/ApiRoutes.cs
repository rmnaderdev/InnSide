namespace InnSide.Contracts;

/// <summary>
/// Well-known paths shared by the server and its clients.
/// </summary>
public static class ApiRoutes
{
    public const string ApiPrefix = "/api";
    public const string HubsPrefix = "/hubs";
    public const string Hub = HubsPrefix + "/innside";
    public const string Version = ApiPrefix + "/version";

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

    /// <summary>Everyone at the signed-in user's property, by department, then name.</summary>
    public const string Users = ApiPrefix + "/users";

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

    public static class ShiftNotes
    {
        /// <summary>
        /// GET: the log, newest first, filtered by the query parameters <c>since</c> (a UTC time),
        /// <c>date</c> (a shift date), <c>shift</c> (a shift name) and <c>departmentId</c> (notes to
        /// that department and to everyone). POST: write a note.
        /// </summary>
        public const string Prefix = ApiPrefix + "/shift-notes";

        /// <summary>Must-read notes the signed-in user still has to acknowledge, whenever they were written.</summary>
        public const string MustRead = Prefix + "/must-read";

        public static string Acknowledge(Guid id) => $"{Prefix}/{id}/acknowledge";
    }

    public static class PushDevices
    {
        public const string Prefix = ApiPrefix + "/push-devices";

        /// <summary>
        /// PUT: send the signed-in user's notifications to this phone (its Firebase Installation ID).
        /// DELETE: stop.
        /// </summary>
        public static string ById(string installationId) => $"{Prefix}/{Uri.EscapeDataString(installationId)}";
    }

    public static class Demo
    {
        /// <summary>POST, managers only, with demo mode on: puts the demo hotel back to its seeded state.</summary>
        public const string Reset = ApiPrefix + "/demo/reset";
    }

    public static class Conversations
    {
        /// <summary>
        /// The signed-in user's conversations: All staff, their department's channel, the other
        /// channels, then their direct messages, latest first.
        /// </summary>
        public const string Prefix = ApiPrefix + "/conversations";

        /// <summary>POST: open the direct message with someone, starting it if there isn't one yet.</summary>
        public const string Direct = Prefix + "/direct";

        public static string ById(Guid id) => $"{Prefix}/{id}";

        /// <summary>
        /// GET: the latest page of messages, oldest first. With the query parameter <c>before</c>
        /// (a UTC time), the page of messages sent before then. POST: send a message.
        /// </summary>
        public static string Messages(Guid id) => $"{ById(id)}/messages";

        /// <summary>POST: the signed-in user has read everything in the conversation so far.</summary>
        public static string Read(Guid id) => $"{ById(id)}/read";
    }
}
