using System;
using System.Collections.Generic;
using System.Linq;

#region ENUMS

public enum ItemStatus
{
    Available,
    Borrowed,
    Reserved,
    Damaged
}

public enum ItemCondition
{
    New,
    Good,
    Worn,
    Damaged
}

#endregion

#region CUSTOM EXCEPTIONS

public class CannotBorrowException : Exception
{
    public CannotBorrowException(string message) : base(message) { }
}

public class MaximumItemsReachedException : Exception
{
    public MaximumItemsReachedException(string message) : base(message) { }
}

#endregion

#region INTERFACE

public interface ILoanable
{
    string Id { get; }
    string Title { get; }
    int PublicationYear { get; }
    ItemStatus Status { get; }
    int MaxBorrowDays { get; }

    void MarkBorrowed();
    void MarkReturned();
    void MarkReserved();
}

#endregion

#region LIBRARY ITEMS

public abstract class LibraryItem : ILoanable
{
    private readonly Queue<LibraryMember> _reservationQueue = new();

    protected LibraryItem(string id, string title, int year, int maxDays)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id cannot be empty.");

        if (year > DateTime.Now.Year)
            throw new ArgumentException("Publication year cannot be in the future.");

        Id = id;
        Title = title;
        PublicationYear = year;
        MaxBorrowDays = maxDays;
        Status = ItemStatus.Available;
        Condition = ItemCondition.Good;
    }

    public string Id { get; }
    public string Title { get; }
    public int PublicationYear { get; }
    public int MaxBorrowDays { get; }
    public ItemStatus Status { get; private set; }
    public ItemCondition Condition { get; private set; }

    public void MarkBorrowed() => Status = ItemStatus.Borrowed;
    public void MarkReturned() => Status = ItemStatus.Available;
    public void MarkReserved() => Status = ItemStatus.Reserved;

    public void ReportDamage()
    {
        Condition = ItemCondition.Damaged;
        Status = ItemStatus.Damaged;
    }

    public void AddReservation(LibraryMember member)
    {
        _reservationQueue.Enqueue(member);
        Status = ItemStatus.Reserved;
    }

    public LibraryMember? GetNextReservation()
    {
        return _reservationQueue.Count > 0 ? _reservationQueue.Dequeue() : null;
    }

    public override string ToString()
        => $"{Title} ({PublicationYear}) [{Status}]";
}

public class Book : LibraryItem
{
    public string Author { get; }

    public Book(string id, string title, string author, int year)
        : base(id, title, year, 14)
    {
        Author = author;
    }

    public override string ToString()
        => $"Book: {Title} by {Author} - {Status}";
}

public class Magazine : LibraryItem
{
    public int IssueNumber { get; }
    public string PublicationMonth { get; }

    public Magazine(string id, string title, int issue, string month, int year)
        : base(id, title, year, 7)
    {
        IssueNumber = issue;
        PublicationMonth = month;
    }

    public override string ToString()
        => $"Magazine: {Title} Issue {IssueNumber} ({PublicationMonth}) - {Status}";
}

public class Audiobook : LibraryItem
{
    public string Narrator { get; }
    public int DurationMinutes { get; }

    public Audiobook(string id, string title, string narrator, int duration, int year)
        : base(id, title, year, 21)
    {
        if (duration <= 0)
            throw new ArgumentException("Duration must be positive.");

        Narrator = narrator;
        DurationMinutes = duration;
    }

    public override string ToString()
        => $"Audiobook: {Title} narrated by {Narrator} ({DurationMinutes} min) - {Status}";
}

#endregion

#region MEMBERS

public abstract class LibraryMember
{
    protected LibraryMember(string id, string name)
    {
        Id = id;
        Name = name;
    }

    private readonly List<Loan> _loans = new();

    public string Id { get; }
    public string Name { get; }

    public IReadOnlyList<Loan> ActiveLoans => _loans.Where(l => !l.IsReturned).ToList();

    public abstract int MaxItemsAllowed { get; }
    public abstract int LoanExtensionDays { get; }
    public virtual bool CanReserve => false;

    public void AddLoan(Loan loan)
    {
        if (ActiveLoans.Count >= MaxItemsAllowed)
            throw new MaximumItemsReachedException("Maximum borrow limit reached.");

        _loans.Add(loan);
    }

    public bool HasOverdueLoans(DateOnly today)
        => ActiveLoans.Any(l => l.IsOverdue(today));

    public override string ToString()
        => $"{Name} ({GetType().Name}) - Active Loans: {ActiveLoans.Count}";
}

public class RegularMember : LibraryMember
{
    public RegularMember(string id, string name) : base(id, name) { }

    public override int MaxItemsAllowed => 5;
    public override int LoanExtensionDays => 7;
}

public class PremiumMember : LibraryMember
{
    public PremiumMember(string id, string name) : base(id, name) { }

    public override int MaxItemsAllowed => 12;
    public override int LoanExtensionDays => 14;
    public override bool CanReserve => true;
}

#endregion

#region LOAN

public class Loan
{
    public Loan(LibraryMember member, LibraryItem item, DateOnly borrowDate)
    {
        Member = member;
        Item = item;
        BorrowDate = borrowDate;
        DueDate = borrowDate.AddDays(item.MaxBorrowDays);
    }

    public LibraryMember Member { get; }
    public LibraryItem Item { get; }
    public DateOnly BorrowDate { get; }
    public DateOnly DueDate { get; private set; }
    public DateOnly? ReturnDate { get; private set; }
    private bool Renewed { get; set; }

    public bool IsReturned => ReturnDate.HasValue;

    public void Return(DateOnly date)
    {
        ReturnDate = date;
    }

    public void Renew()
    {
        if (Renewed)
            throw new CannotBorrowException("Loan already renewed once.");

        DueDate = DueDate.AddDays(Member.LoanExtensionDays);
        Renewed = true;
    }

    public bool IsOverdue(DateOnly today)
        => !IsReturned && today > DueDate;

    public decimal CalculateFine(DateOnly today)
    {
        DateOnly compareDate = IsReturned ? ReturnDate!.Value : today;
        int daysLate = (compareDate.DayNumber - DueDate.DayNumber);

        return daysLate > 0 ? daysLate * 1.5m : 0;
    }

    public override string ToString()
        => $"{Item.Title} borrowed by {Member.Name}, Due: {DueDate}, Returned: {ReturnDate}";
}

#endregion

#region DTO

public record OverdueLoanInfo(string MemberName, string ItemTitle, int DaysOverdue, decimal Fine);

#endregion

#region LIBRARY

public class Library
{
    private readonly List<LibraryItem> _items = new();
    private readonly List<LibraryMember> _members = new();
    private readonly List<Loan> _loans = new();

    public void AddItem(LibraryItem item) => _items.Add(item);
    public void RegisterMember(LibraryMember member) => _members.Add(member);

    public void Borrow(string memberId, string itemId, DateOnly today)
    {
        var member = _members.First(m => m.Id == memberId);
        var item = _items.First(i => i.Id == itemId);

        if (member.HasOverdueLoans(today))
            throw new CannotBorrowException("Member has overdue loans.");

        if (item.Status != ItemStatus.Available)
            throw new CannotBorrowException("Item is not available.");

        var loan = new Loan(member, item, today);
        member.AddLoan(loan);
        item.MarkBorrowed();
        _loans.Add(loan);
    }

    public void Return(string itemId, DateOnly today)
    {
        var loan = _loans.First(l => l.Item.Id == itemId && !l.IsReturned);
        loan.Return(today);
        loan.Item.MarkReturned();
    }

    public void Renew(string itemId)
    {
        var loan = _loans.First(l => l.Item.Id == itemId && !l.IsReturned);
        loan.Renew();
    }

    public List<OverdueLoanInfo> GetOverdues(DateOnly today)
    {
        return _loans
            .Where(l => l.IsOverdue(today))
            .Select(l =>
            {
                int days = today.DayNumber - l.DueDate.DayNumber;
                return new OverdueLoanInfo(
                    l.Member.Name,
                    l.Item.Title,
                    days,
                    l.CalculateFine(today));
            })
            .ToList();
    }

    public IEnumerable<LibraryItem> FindByTitle(string keyword)
        => _items.Where(i => i.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase));
}

#endregion

#region DEMO PROGRAM

public class Program
{
    public static void Main()
    {
        var library = new Library();
        var today = new DateOnly(2026, 3, 1);

        // Add items
        library.AddItem(new Book("B1", "Clean Code", "Robert Martin", 2008));
        library.AddItem(new Book("B2", "Domain-Driven Design", "Eric Evans", 2003));
        library.AddItem(new Magazine("M1", "Tech Monthly", 42, "January", 2025));
        library.AddItem(new Magazine("M2", "Science Today", 15, "February", 2025));
        library.AddItem(new Audiobook("A1", "Atomic Habits", "James Clear", 320, 2018));
        library.AddItem(new Audiobook("A2", "Deep Work", "Cal Newport", 280, 2016));

        // Register members
        library.RegisterMember(new RegularMember("R1", "Alice"));
        library.RegisterMember(new RegularMember("R2", "Bob"));
        library.RegisterMember(new PremiumMember("P1", "Charlie"));

        try { library.Borrow("R1", "B1", today); } catch (Exception ex) { Console.WriteLine(ex.Message); }
        try { library.Borrow("R1", "M1", today); } catch (Exception ex) { Console.WriteLine(ex.Message); }
        try { library.Borrow("P1", "A1", today); } catch (Exception ex) { Console.WriteLine(ex.Message); }

        // Force overdue (simulate older borrow)
        library.Borrow("R2", "B2", today.AddDays(-20));

        // Renew once
        try { library.Renew("B1"); } catch (Exception ex) { Console.WriteLine(ex.Message); }

        // Return one
        library.Return("M1", today);

        Console.WriteLine("\n--- Overdue Loans ---");
        var overdues = library.GetOverdues(today);
        foreach (var o in overdues)
        {
            Console.WriteLine($"{o.MemberName} - {o.ItemTitle} - {o.DaysOverdue} days - Fine: ${o.Fine}");
        }
    }
}

#endregion