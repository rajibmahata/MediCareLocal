namespace MediCareLocal.Application;

/// <summary>What people see of this installation. From the settings <c>App:ProductName</c> and <c>App:PublicUrl</c>.</summary>
public interface IAppInfo
{
    string ProductName { get; }

    /// <summary>Where people open the app, without a slash at the end.</summary>
    string PublicUrl { get; }
}
