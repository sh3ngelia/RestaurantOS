namespace RestaurantOS.Domain.Common;

// An order has as many courses as it needs. The last number only catches typos.
public static class Courses
{
    public const int First = 1;
    public const int Last = 20;

    public static void Validate(int course)
    {
        if (course is < First or > Last)
            throw new DomainException($"A course is a number from {First} to {Last}.");
    }
}
