-- ============================================================
-- Bổ sung dữ liệu thời gian cho các trận đã có cơ thủ 1, cơ thủ 2,
-- bàn và trạng thái 'ongoing'/'completed' nhưng thiếu scheduled_time.
-- Chạy trong Supabase > SQL Editor (sau 03 & 04).
-- Lưu ý: DB không lưu thời điểm kết thúc thực tế của trận cũ,
-- nên với trận 'completed' thời gian được dựng lại theo thứ tự vòng/trận
-- trên từng bàn, sát mốc hiện tại và không đè lên lịch đã có.
-- ============================================================

with base as (
    select m.id,
           m.tournament_id,
           m.table_id,
           m.round_name,
           m.match_number,
           m.status,
           case when m.estimated_minutes between 15 and 300
                then m.estimated_minutes
                else coalesce(t.match_duration_minutes, 45) end as dur,
           coalesce(t.break_minutes, 5) as brk,
           coalesce(t.schedule_start_date, t.start_date) as tour_start,
           tb.updated_at as table_updated_at,
           tb.current_match_id
      from public.matches m
      left join public.tournaments t on t.id = m.tournament_id
      left join public.tables tb on tb.id = m.table_id
     where m.scheduled_time is null
       and m.status in ('ongoing', 'completed')
       and m.player1_id is not null
       and m.player2_id is not null
       and m.table_id is not null
),
ordered as (
    select *,
           sum(dur + brk) over (
               partition by table_id
               order by case when round_name = 'GROUP' then 0 else 1 end,
                        case round_name when 'KO_16' then 4 when 'KO_8' then 3
                                        when 'KO_4' then 2 when 'KO_2' then 1 else 0 end desc,
                        match_number
               rows between unbounded preceding and 1 preceding
           ) as cum_before,
           sum(dur + brk) over (partition by table_id) as total_min
      from base
),
slots as (
    select id, dur,
           case when status = 'ongoing'
                then case when current_match_id = id
                           and table_updated_at between now() - interval '24 hours'
                                                    and now() + interval '5 minutes'
                          then table_updated_at
                          else now() end
                else greatest(
                    tour_start,
                    now() - make_interval(mins => greatest(0, total_min - coalesce(cum_before, 0) - dur))
                )
           end as start_ts
      from ordered
)
update public.matches m
   set scheduled_time     = s.start_ts,
       scheduled_end_time = s.start_ts + make_interval(mins => s.dur),
       estimated_minutes  = s.dur
  from slots s
 where m.id = s.id;
