namespace API.DTOs.Users;

// One agent for the reassign and default-agent pickers: their category (null when they have none)
// and whether they are that category's default agent — such an agent cannot be moved to another
// category until it gets a new default agent. Serialized as
// { id, name, categoryId, categoryName, isDefaultAgent }.
public record AgentDto(string Id, string Name, string? CategoryId, string? CategoryName, bool IsDefaultAgent);
