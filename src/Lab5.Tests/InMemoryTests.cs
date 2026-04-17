using Lab5.Data;
using Lab5.Data.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Lab5.Tests;

/// <summary>
/// Task 1 — Tests using InMemory database provider.
/// InMemory is the fastest option for testing basic CRUD operations and LINQ queries.
/// However, it does NOT enforce relational constraints (foreign keys, unique indexes, cascade deletes).
/// Each test uses a unique database name via Guid.NewGuid() for isolation.
/// </summary>
public class InMemoryTests
{
    private AppDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        var context = new AppDbContext(options);
        return context;
    }

    #region CRUD Tests

    [Fact]
    public async Task AddAsync_ValidStudent_SavesSuccessfully()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var repo = new StudentRepository(context);
        var student = new Student
        {
            FullName = "John Doe",
            Email = "john@example.com",
            EnrollmentDate = DateTime.UtcNow
        };

        // Act
        await repo.AddAsync(student);

        // Assert
        var saved = await context.Students.FirstOrDefaultAsync(s => s.Email == "john@example.com");
        saved.ShouldNotBeNull();
        saved.FullName.ShouldBe("John Doe");
        saved.Id.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllStudents()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var repo = new StudentRepository(context);
        context.Students.AddRange(
            new Student { FullName = "Alice", Email = "alice@test.com", EnrollmentDate = DateTime.UtcNow },
            new Student { FullName = "Bob", Email = "bob@test.com", EnrollmentDate = DateTime.UtcNow }
        );
        await context.SaveChangesAsync();

        // Act
        var result = await repo.GetAllAsync();

        // Assert
        result.Count.ShouldBe(2);
    }

    [Fact]
    public async Task UpdateAsync_ChangesStudentData()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var repo = new StudentRepository(context);
        var student = new Student
        {
            FullName = "Original Name",
            Email = "original@test.com",
            EnrollmentDate = DateTime.UtcNow
        };
        context.Students.Add(student);
        await context.SaveChangesAsync();

        // Act
        student.FullName = "Updated Name";
        await repo.UpdateAsync(student);

        // Assert
        var updated = await context.Students.FindAsync(student.Id);
        updated.ShouldNotBeNull();
        updated.FullName.ShouldBe("Updated Name");
    }

    [Fact]
    public async Task DeleteAsync_RemovesStudent()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var repo = new StudentRepository(context);
        var student = new Student
        {
            FullName = "To Delete",
            Email = "delete@test.com",
            EnrollmentDate = DateTime.UtcNow
        };
        context.Students.Add(student);
        await context.SaveChangesAsync();

        // Act
        await repo.DeleteAsync(student.Id);

        // Assert
        var deleted = await context.Students.FindAsync(student.Id);
        deleted.ShouldBeNull();
    }

    #endregion

    #region Navigation Properties

    [Fact]
    public async Task GetByIdAsync_IncludesEnrollments()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var course = new Course { Title = "Testing 101", Credits = 3 };
        var student = new Student
        {
            FullName = "Jane Smith",
            Email = "jane@example.com",
            EnrollmentDate = DateTime.UtcNow,
            Enrollments = new List<Enrollment>
            {
                new Enrollment { Course = course, Grade = 95 }
            }
        };
        context.Students.Add(student);
        await context.SaveChangesAsync();

        var repo = new StudentRepository(context);

        // Act
        var result = await repo.GetByIdAsync(student.Id);

        // Assert
        // Note: InMemory loads navigation properties if they are tracked in the same context,
        // but does not enforce Include() the same way a relational provider would.
        result.ShouldNotBeNull();
        result.Enrollments.ShouldNotBeNull();
        result.Enrollments.Count.ShouldBe(1);
        result.Enrollments.First().Grade.ShouldBe(95m);
    }

    #endregion

    #region GetTopStudentsAsync

    [Fact]
    public async Task GetTopStudentsAsync_ReturnsOrderedByAverageGrade()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var course1 = new Course { Title = "Math", Credits = 4 };
        var course2 = new Course { Title = "Science", Credits = 3 };

        var studentA = new Student
        {
            FullName = "Alice",
            Email = "alice@test.com",
            EnrollmentDate = DateTime.UtcNow,
            Enrollments = new List<Enrollment>
            {
                new Enrollment { Course = course1, Grade = 70 },
                new Enrollment { Course = course2, Grade = 80 }
            }
        };
        var studentB = new Student
        {
            FullName = "Bob",
            Email = "bob@test.com",
            EnrollmentDate = DateTime.UtcNow,
            Enrollments = new List<Enrollment>
            {
                new Enrollment { Course = course1, Grade = 90 },
                new Enrollment { Course = course2, Grade = 95 }
            }
        };

        context.Students.AddRange(studentA, studentB);
        await context.SaveChangesAsync();

        var repo = new StudentRepository(context);

        // Act
        var top = await repo.GetTopStudentsAsync(1);

        // Assert
        top.Count.ShouldBe(1);
        top.First().FullName.ShouldBe("Bob"); // avg 92.5 > avg 75
    }

    [Fact]
    public async Task GetTopStudentsAsync_ExcludesStudentsWithoutGrades()
    {
        // Arrange
        using var context = CreateInMemoryContext();
        var course = new Course { Title = "Math", Credits = 4 };

        var studentWithGrade = new Student
        {
            FullName = "Graded",
            Email = "graded@test.com",
            EnrollmentDate = DateTime.UtcNow,
            Enrollments = new List<Enrollment>
            {
                new Enrollment { Course = course, Grade = 85 }
            }
        };
        var studentWithoutGrade = new Student
        {
            FullName = "Ungraded",
            Email = "ungraded@test.com",
            EnrollmentDate = DateTime.UtcNow,
            Enrollments = new List<Enrollment>
            {
                new Enrollment { Course = course, Grade = null }
            }
        };

        context.Students.AddRange(studentWithGrade, studentWithoutGrade);
        await context.SaveChangesAsync();

        var repo = new StudentRepository(context);

        // Act
        var top = await repo.GetTopStudentsAsync(10);

        // Assert
        top.Count.ShouldBe(1);
        top.First().FullName.ShouldBe("Graded");
    }

    #endregion
}
