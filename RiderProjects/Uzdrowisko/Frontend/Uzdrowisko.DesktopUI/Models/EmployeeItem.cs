using System;
using System.Collections.Generic;
using System.Linq;
using SharedStructures.Dtos.Employee;
using SharedStructures.Dtos.Role;
using Uzdrowisko.Infrastructure.DataBase.Entities;

namespace Uzdrowisko.DesktopUI.Models;

public class EmployeeItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    
    public List<RoleItem> Roles { get; set; } = new();

    public bool Active { get; set; }
    public DateTime CreatedAt { get; set; }
    

    public string FullName => $"{Name} {Surname}";
    
    public string FullAddress => $"{Address}, {City}, {PostalCode}";

    public string StatusDisplay => Active ? "Aktywny" : "Nieaktywny";
    
    public static EmployeeItem FromDto(EmployeeResponseDto dto)
    {
        return new EmployeeItem
        {
            Id = dto.Id,
            Name = dto.Name,
            Surname = dto.Surname,
            Email = dto.Email,
            DateOfBirth = dto.DateOfBirth,
            PhoneNumber = dto.PhoneNumber,
            Address = dto.Address,
            City = dto.City,
            PostalCode = dto.PostalCode,
            Active = dto.Active,
            CreatedAt = dto.CreatedAt,
            Roles = dto.Qualifications.Select(x => RoleItem.FromDto(x)).ToList()
        };
    }
}