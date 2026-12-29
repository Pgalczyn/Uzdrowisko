using System.ComponentModel.DataAnnotations;

namespace SharedStructures.Dtos;

public class ChangePasswordDto
{
    public required int UserId{ get; set; }
    
    [Required(ErrorMessage = "Hasło jest wymagane.")]
    [MinLength(8, ErrorMessage = "Hasło musi mieć co najmniej 8 znaków.")]
    public required string NewPassword { get; set; }
    
    
    
}