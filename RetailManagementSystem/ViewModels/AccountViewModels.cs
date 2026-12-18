using System.ComponentModel.DataAnnotations;

namespace RetailManagementSystem.ViewModels;
public class LoginVm { [Required, EmailAddress] public string Email { get; set; } = ""; [Required,DataType(DataType.Password)] public string Password { get; set; } = ""; }
public class RegisterVm { [Required, StringLength(160)] public string FullName { get; set; } = ""; [Required, StringLength(256)] public string UserName { get; set; } = ""; [Required, EmailAddress] public string Email { get; set; } = ""; [Required, MinLength(8), DataType(DataType.Password)] public string Password { get; set; } = ""; [Required, Compare(nameof(Password)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = ""; }
public class CreateUserVm : RegisterVm { [Required] public string Role { get; set; } = "Cashier"; public int? BranchId { get; set; } }
public class RegisterClientVm : RegisterVm { [Required, StringLength(40)] public string Phone { get; set; } = ""; [StringLength(300)] public string? Address { get; set; } }
public class UserRowVm { public RetailManagementSystem.Models.ApplicationUser User { get; set; } = new(); public List<string> Roles { get; set; } = []; public string? BranchName { get; set; } }
