namespace API.Models.Enums;

// The kinds of bell messages (data-model.md). Stored as text ("Commented") like every enum here.
public enum NotificationType
{
    Commented,
    StatusChanged,
    Reopened,
    Assigned
}
