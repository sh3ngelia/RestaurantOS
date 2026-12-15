using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;
using static RestaurantOS.Domain.Tests.TestData;

namespace RestaurantOS.Domain.Tests;

public class ReservationTests
{
    private static readonly DateTime Tonight = Now.AddHours(2);

    [Fact]
    public void Constructor_TimeInPast_Throws()
    {
        Assert.Throws<DomainException>(() =>
            new Reservation(Guid.NewGuid(), "Nino", "0176 1234567", 2, Now.AddMinutes(-1), Now, createdByUserId: Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_TimeEqualToNow_Throws()
    {
        Assert.Throws<DomainException>(() =>
            new Reservation(Guid.NewGuid(), "Nino", "0176 1234567", 2, Now, Now, createdByUserId: Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_NoCreatorOrCustomer_Throws()
    {
        Assert.Throws<DomainException>(() =>
            new Reservation(Guid.NewGuid(), "Nino", "0176 1234567", 2, Tonight, Now));
    }

    [Theory]
    [InlineData("", "0176 1234567", 2)]
    [InlineData("Nino", " ", 2)]
    [InlineData("Nino", "0176 1234567", 0)]
    public void Constructor_InvalidGuestInfo_Throws(string guestName, string phone, int guestCount)
    {
        Assert.Throws<DomainException>(() =>
            new Reservation(Guid.NewGuid(), guestName, phone, guestCount, Tonight, Now, createdByUserId: Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_CreatedByStaff_IsConfirmed()
    {
        var reservation = StaffReservation(Tonight);

        Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
    }

    [Fact]
    public void Constructor_CustomerOnly_IsPending()
    {
        var reservation = new Reservation(Guid.NewGuid(), "Nino", "0176 1234567", 2, Tonight, Now, customerId: Guid.NewGuid());

        Assert.Equal(ReservationStatus.Pending, reservation.Status);
    }

    [Fact]
    public void Confirm_AlreadyConfirmed_Throws()
    {
        var reservation = StaffReservation(Tonight);

        Assert.Throws<DomainException>(() => reservation.Confirm());
    }

    [Fact]
    public void MarkAsArrived_Pending_Throws()
    {
        var reservation = new Reservation(Guid.NewGuid(), "Nino", "0176 1234567", 2, Tonight, Now, customerId: Guid.NewGuid());

        Assert.Throws<DomainException>(() => reservation.MarkAsArrived());
    }

    [Fact]
    public void MarkAsNoShow_BeforeReservationTime_Throws()
    {
        var reservation = StaffReservation(Tonight);

        Assert.Throws<DomainException>(() => reservation.MarkAsNoShow(Tonight.AddMinutes(-1)));
    }

    [Fact]
    public void MarkAsNoShow_AfterReservationTime_IsNoShow()
    {
        var reservation = StaffReservation(Tonight);

        reservation.MarkAsNoShow(Tonight.AddMinutes(30));

        Assert.Equal(ReservationStatus.NoShow, reservation.Status);
    }

    [Fact]
    public void MarkAsNoShow_Pending_Throws()
    {
        var reservation = new Reservation(Guid.NewGuid(), "Nino", "0176 1234567", 2, Tonight, Now, customerId: Guid.NewGuid());

        Assert.Throws<DomainException>(() => reservation.MarkAsNoShow(Tonight.AddMinutes(30)));
    }

    [Fact]
    public void Reschedule_ToPast_Throws()
    {
        var reservation = StaffReservation(Tonight);

        Assert.Throws<DomainException>(() => reservation.Reschedule(Now.AddMinutes(-1), Now));
    }

    [Fact]
    public void Reschedule_Cancelled_Throws()
    {
        var reservation = StaffReservation(Tonight);
        reservation.Cancel();

        Assert.Throws<DomainException>(() => reservation.Reschedule(Tonight.AddHours(1), Now));
    }
}
