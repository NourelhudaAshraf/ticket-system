namespace API.DTOs.Categories;

// What the API returns for a category. Deleted categories are only returned to admins who ask for
// them (GET /categories?includeDeleted=true, FR-155), with IsDeleted = true. Customers only need
// Id and Name to pick a category, so CategoryService leaves the agent fields null for them.
// DefaultAgentName and AgentCount are not stored; they are looked up from users when listing.
public record CategoryDto(
    string Id,
    string Name,
    string? DefaultAgentId,
    string? DefaultAgentName,
    int? AgentCount,
    bool IsDeleted);
