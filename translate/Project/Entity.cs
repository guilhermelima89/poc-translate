using System.ComponentModel.DataAnnotations;

namespace translate.Project;

public abstract class Entity
{
    [Key]
    public int Id { get; set; }
}
