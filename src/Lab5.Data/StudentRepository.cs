using Lab5.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace Lab5.Data;

public class StudentRepository
{
    private readonly AppDbContext _context;

    public StudentRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Get a student by ID, including their enrollments and courses.
    /// </summary>
    public async Task<Student?> GetByIdAsync(int id)
    {
        return await _context.Students
            .Include(s => s.Enrollments)
            .ThenInclude(e => e.Course)
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    /// <summary>
    /// Get all students.
    /// </summary>
    public async Task<List<Student>> GetAllAsync()
    {
        return await _context.Students.ToListAsync();
    }

    /// <summary>
    /// Add a new student.
    /// </summary>
    public async Task AddAsync(Student student)
    {
        _context.Students.Add(student);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Update an existing student.
    /// </summary>
    public async Task UpdateAsync(Student student)
    {
        _context.Students.Update(student);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Delete a student by ID.
    /// </summary>
    public async Task DeleteAsync(int id)
    {
        var student = await _context.Students.FindAsync(id);
        if (student != null)
        {
            _context.Students.Remove(student);
            await _context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Get top students ordered by highest average grade.
    /// Only students who have graded enrollments are included.
    /// </summary>
    public async Task<List<Student>> GetTopStudentsAsync(int count)
    {
        return await _context.Students
            .Include(s => s.Enrollments)
            .Where(s => s.Enrollments.Any(e => e.Grade.HasValue))
            .OrderByDescending(s => s.Enrollments
                .Where(e => e.Grade.HasValue)
                .Average(e => e.Grade!.Value))
            .Take(count)
            .ToListAsync();
    }

    /// <summary>
    /// Bulk inserts records for load testing purposes.
    /// </summary>
    public async Task AddSeedDataAsync(int count)
    {
        var course = new Course { Title = "Load Testing 101", Credits = 3 };
        _context.Courses.Add(course);
        
        var students = new List<Student>(count);
        for (int i = 0; i < count; i++)
        {
            var student = new Student 
            { 
                FullName = $"Test Student {i}", 
                Email = $"student{i}_{Guid.NewGuid()}@test.com", 
                EnrollmentDate = DateTime.UtcNow 
            };
            
            if (i % 10 == 0)
            {
                student.Enrollments.Add(new Enrollment { Course = course, Grade = 85 + (i % 15) });
            }
            students.Add(student);
        }
        
        await _context.Students.AddRangeAsync(students);
        await _context.SaveChangesAsync();
    }
}
