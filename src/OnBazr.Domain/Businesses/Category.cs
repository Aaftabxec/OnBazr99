using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

public class Category : Entity
{
    private Category() { }

    public string Slug { get; private set; } = "";
    public string Name { get; private set; } = "";

    public static Category Create(string slug, string name)
    {
        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(name))
            throw new DomainException("Category slug and name are required.");
        return new Category { Slug = slug.Trim().ToLowerInvariant(), Name = name.Trim() };
    }

    /// <summary>Changes only the name shown to people. The slug stays, so shops and links keep working.</summary>
    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Category slug and name are required.");
        Name = name.Trim();
    }
}
