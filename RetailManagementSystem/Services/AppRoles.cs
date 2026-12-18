namespace RetailManagementSystem.Services;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Employee = "Employee";
    public const string Cashier = "Cashier";
    public const string Delivery = "Delivery";
    public const string Client = "Client";

    public static readonly string[] All = { Admin, Manager, Employee, Cashier, Delivery, Client };
    /// <summary>Roles a Manager may create (always inside the manager's own branch).</summary>
    public static readonly string[] CreatableByManager = { Employee, Cashier, Delivery };
}
