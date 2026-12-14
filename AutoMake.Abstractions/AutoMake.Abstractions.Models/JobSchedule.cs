using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoMake.Abstractions.Models;

public class JobSchedule
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);

	public string JobName { get; set; } = "";

	public string JobPath { get; set; } = "";

	public ScheduleType Type { get; set; }

	public bool IsEnabled { get; set; } = true;

	public int Hour { get; set; } = 9;

	public int Minute { get; set; }

	public DayOfWeek DayOfWeek { get; set; } = DayOfWeek.Monday;

	public List<DayOfWeek> DaysOfWeek { get; set; } = new List<DayOfWeek>();

	public int DayOfMonth { get; set; } = 1;

	public int IntervalMinutes { get; set; } = 60;

	public int? CustomOverdueMinutes { get; set; }

	public DateTime? LastRun { get; set; }

	public DateTime? NextRun { get; set; }

	public string Summary => Type switch
	{
		ScheduleType.Weekdays => $"Thứ Hai đến Thứ Sáu lúc {Hour:00}:{Minute:00}", 
		ScheduleType.Daily => $"Daily Plan {Hour:00}:{Minute:00}", 
		ScheduleType.Weekly => WeeklySummary(), 
		ScheduleType.Monthly => $"Hằng tháng ngày {DayOfMonth} lúc {Hour:00}:{Minute:00}", 
		ScheduleType.Interval => $"Mỗi {IntervalMinutes} phút", 
		_ => "Không có lịch", 
	};

	public void UpdateNextRun()
	{
		if (!IsEnabled || Type == ScheduleType.None)
		{
			NextRun = null;
			return;
		}
		DateTime now = DateTime.Now;
		NextRun = Type switch
		{
			ScheduleType.Daily => NextDaily(now), 
			ScheduleType.Weekdays => NextWeekday(now), 
			ScheduleType.Weekly => NextWeekly(now), 
			ScheduleType.Monthly => NextMonthly(now), 
			ScheduleType.Interval => now.AddMinutes(IntervalMinutes), 
			_ => null, 
		};
	}

	private DateTime NextDaily(DateTime from)
	{
		DateTime dateTime = from.Date.AddHours(Hour).AddMinutes(Minute);
		if (!(dateTime > from))
		{
			return dateTime.AddDays(1.0);
		}
		return dateTime;
	}

	private DateTime NextWeekly(DateTime from)
	{
		List<DayOfWeek> daysOfWeek = DaysOfWeek;
		HashSet<DayOfWeek> hashSet = ((daysOfWeek != null && daysOfWeek.Count > 0) ? DaysOfWeek.ToHashSet() : new HashSet<DayOfWeek> { DayOfWeek });
		for (int i = 0; i <= 7; i++)
		{
			DateTime dateTime = from.Date.AddDays(i).AddHours(Hour).AddMinutes(Minute);
			if (dateTime > from && hashSet.Contains(dateTime.DayOfWeek))
			{
				return dateTime;
			}
		}
		throw new InvalidOperationException("Không tìm được ngày chạy tiếp theo");
	}

	private DateTime NextMonthly(DateTime from)
	{
		int day = Math.Clamp(DayOfMonth, 1, 28);
		DateTime dateTime = new DateTime(from.Year, from.Month, day, Hour, Minute, 0);
		if (dateTime <= from)
		{
			return dateTime.AddMonths(1);
		}
		return dateTime;
	}

	private DateTime NextWeekday(DateTime from)
	{
		DateTime dateTime = from.Date.AddHours(Hour).AddMinutes(Minute);
		if (dateTime <= from)
		{
			dateTime = dateTime.AddDays(1.0);
		}
		while (true)
		{
			DayOfWeek dayOfWeek = dateTime.DayOfWeek;
			if ((dayOfWeek != DayOfWeek.Sunday && dayOfWeek != DayOfWeek.Saturday) || 1 == 0)
			{
				break;
			}
			dateTime = dateTime.AddDays(1.0);
		}
		return dateTime;
	}

	private string WeeklySummary()
	{
		List<DayOfWeek> daysOfWeek = DaysOfWeek;
		IEnumerable<DayOfWeek> enumerable2;
		if (daysOfWeek == null || daysOfWeek.Count <= 0)
		{
			IEnumerable<DayOfWeek> enumerable = new DayOfWeek[1] { DayOfWeek };
			enumerable2 = enumerable;
		}
		else
		{
			IEnumerable<DayOfWeek> enumerable = DaysOfWeek.Distinct().OrderBy(DayOrder);
			enumerable2 = enumerable;
		}
		IEnumerable<DayOfWeek> source = enumerable2;
		return $"Hằng tuần {string.Join(", ", source.Select(DayOfWeekVi))} lúc {Hour:00}:{Minute:00}";
	}

	private static int DayOrder(DayOfWeek day)
	{
		if (day != DayOfWeek.Sunday)
		{
			return (int)day;
		}
		return 7;
	}

	private static string DayOfWeekVi(DayOfWeek d)
	{
		return d switch
		{
			DayOfWeek.Monday => "Thứ Hai", 
			DayOfWeek.Tuesday => "Thứ Ba", 
			DayOfWeek.Wednesday => "Thứ Tư", 
			DayOfWeek.Thursday => "Thứ Năm", 
			DayOfWeek.Friday => "Thứ Sáu", 
			DayOfWeek.Saturday => "Thứ Bảy", 
			DayOfWeek.Sunday => "Chủ Nhật", 
			_ => d.ToString(), 
		};
	}
}
