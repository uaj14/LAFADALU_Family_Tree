using System.ComponentModel.DataAnnotations.Schema;

namespace LafadaluFamilyTree.Models;

// The users table has first_name and last_name but no display name column.
// The frontend needs a display name, so it is derived here. It is never stored.
public partial class User
{
    [NotMapped]
    public string DisplayName =>
        string.IsNullOrEmpty(LastName) ? FirstName : $"{FirstName} {LastName}";
}
