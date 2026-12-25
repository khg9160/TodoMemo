"""설명서 만들기: 종이 바탕(이미지) + 실제 화면 캡처 + 글자(HTML) -> PDF -> 확인용 이미지
사용법: python manual/build_manual.py [쪽번호 ...]      (없으면 전부 만들어 할일메모_사용법.pdf 로 저장)"""
import os, shutil, subprocess, sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
from kit import *


def p1(p):
    w = 116
    p.note("cover", W - M - w, 14, w, 19, curl=1.3)
    p.sheet(30, 47, 96, 96, AMBER, 2, 1.1)            # 제목을 쪽지에 손으로 적어 붙인다
    p.body.append('<div style="left:30mm;top:47mm;width:96mm;height:96mm;transform:rotate(-2deg)"><div class="t0" style="position:absolute;left:13mm;top:30mm;white-space:nowrap">할 일 메모<br>사용법</div></div>')
    p.text("t1", "바탕화면에 붙여 두고 쓰는 할 일 쪽지", 33, 156, 110)


def p2(p):
    p.head("어디에 뭐가 있나", "화면은 이게 전부예요. 이름만 한번 훑어보고 넘어가세요.")
    w = 98
    x = (W - w) / 2
    at = p.note("cover", x, TOP, w, 10)

    def label(side, y, target, name, s, dx=0):
        tx, ty = target
        left = side == "l"
        lx = M if left else 219
        p.text("lab", f"<b>{name}</b><br>{s}", lx, y - 3, 62.5, "text-align:right" if left else "")
        ex = M + 62.5 + 2 if left else 217
        kx = x - 5 if left else x + w + 5
        p.svg.append(f'<path d="M{ex} {y} H{kx} L{kx + (3 if left else -3)} {ty} H{tx + dx}" class="lead-line"/><circle cx="{tx + dx}" cy="{ty}" r=".9" fill="#55524e"/>')

    for i, (kind, name) in enumerate((("one", "한 번 클릭"), ("two", "더블클릭"), ("drag", "끌기"), ("right", "우클릭"))):
        gx = 189 + i * 25                              # 이 설명서에서 쓰는 표시
        p.mouse(gx, 19.5, kind, .75)
        p.text("lab", name, gx - 12.5, 30.3, 25, "text-align:center")
    label("l", 57, at.el("Prev"), "이전 날, 다음 날", "하루씩 넘겨요.", -2)
    label("l", 77, at(30, 76), "탭", "날짜별, 언젠가, 완료 목록을 오가요.")
    label("l", 97, at.el("Check"), "박스", "한 번 누르면 완료,<br>두 번 누르면 별표가 붙어요.", -3.4)
    label("l", 121, at(46, 194), "메모", "수정 창에서 적은 내용이에요.", -1)
    label("l", 141, at(54, 229), "별표", "중요하다고 표시한 일이에요.")
    label("l", 177, at.el("Plus"), "할 일 추가", "여기에 적고 Enter를 눌러요.", -2.5)
    a = at.box("Title")
    label("r", 48, at.el("Close"), "닫기", "누르면 시계 옆에 숨어요.", 1.8)
    label("r", 61, at(a[0] + a[2] / 2, 41), "날짜", "누르면 달력이 열리고,<br>끌면 위젯이 움직여요.", 16)
    b = at.box("Badge", "수업")
    label("r", 81, at(b[0] + b[2], b[1] + b[3] / 2), "태그", "누르면 같은 태그만 모아 봐요.", .6)
    label("r", 100, at(199, 138), "반복 표시", "정한 날마다 다시 나타나는<br>일이에요.")
    d = at.box("Due", "D-7")
    label("r", 124, at(d[0] + d[2] / 2, d[1] + d[3] + 3), "마감일", "며칠 남았는지 알려 줘요.<br>하루 전부터 빨간색이에요.")
    label("r", 177, at.el("Gear"), "설정", "바탕색과 투명도를 바꿔요.", 2.8)


def p3(p):
    p.head("적고, 체크하고, 내일로 넘기기", "처음 1분이면 충분해요. 이 세 가지만 알아도 바로 쓸 수 있어요.")
    at = p.note("add-type", M, TOP, span(5), 18, gap=4)
    ix, iy = at.el("Input")
    right, _ = p.oval(at, "Input", pad=.2)
    p.cursor(right - 36, iy + 1, .8)
    p.key(right - 19, iy - 4.2, "Enter", 16)
    p.cap(at, "1. 할 일 적기", "맨 아래 칸을 누르고, 적은 다음 Enter를 누르세요.")

    bx, bw = 142, 60
    cx = W - M - bw
    crop = (0, 181, 230, 124)
    a = p.note("add-done", bx, TOP, bw, 20, crop, gap=7)
    cy = a.iy + a.h / 2
    p.flow(f"M{M + span(5) + 3.5} {cy} H{bx - 4}")
    tx, ty = a.el("Check", "영화 예매하기")
    p.ring(tx, ty, 4)
    p.cursor(tx + 1.6, ty + 1.6, .9)
    p.cap(a, "2. 끝나면 체크하기", "박스를 한 번 누르면")
    b = p.note("add-check", cx, TOP, bw, 20, crop, gap=7)
    p.flow(f"M{bx + bw + 3} {cy} H{cx - 3.5}")
    p.cap(b, "", "줄이 그어져요. 한 번 더 누르면 취소돼요.")

    y2 = 134
    crop = (76, 0, 244, 58)
    a = p.note("base", bx, y2, bw, 20, crop, gap=7)
    cy = a.iy + a.h / 2
    tx, ty = a.el("Next")
    p.ring(tx, ty, 4)
    p.cursor(tx + 1.6, ty + 1.6, .9)
    p.cap(a, "3. 내일 할 일 보기", "오른쪽 화살표를 누르면")
    b = p.note("next", cx, y2, bw, 20, crop, gap=7)
    p.flow(f"M{bx + bw + 3} {cy} H{cx - 3.5}")
    p.cap(b, "", "내일로 넘어가요. 여기에 적으면 내일 할 일이 돼요.")


def p4(p):
    p.head("끝낸 일 체크하고, 중요한 일에 별표 달기", "둘 다 할 일 앞의 박스를 눌러요. 다 했으면 한 번, 잊으면 안 되는 일이면 빠르게 두 번 누르세요.")
    at = p.note("click-before", M, TOP, span(4), 17)
    bx, by = at.el("Check", "도서관 책 반납")
    p.ring(bx, by, 3.9)
    p.cap(at, "누르기 전", "제목 앞의 이 박스를 누를 거예요.")
    p.tip(M, 159, span(4), 35, "두 번 누르는 사이 체크가 잠깐 보여도 괜찮아요. 같은 동작을 한 번 더 하면 되돌아가요.", 1.2)

    # 두 갈래: 누르는 순간 -> 결과
    sx = M + span(4) + 2.5
    lx, r = W / 2, 18
    rx, rw = col(9), span(4)
    for i, (n, kind, title, capt, after, res) in enumerate((
            (1, "one", "한 번 클릭", "바로 체크돼요.", "click-one-after", "줄이 그어지고, 잠시 뒤 맨 아래로 내려가요."),
            (2, "two", "더블클릭", "빠르게 두 번 눌러요.", "click-two-after", "별표만 붙어요. 자리는 그대로예요."))):
        ty = TOP + i * 78
        cy = ty + 36
        end = lx - r - 5
        p.flow(f"M{sx} {by} C{sx + 9} {by} {sx + 5} {cy} {end - 7} {cy} L{end} {cy}")
        p.mouse(lx - r + 5, ty + 7, kind, .88)
        p.text("lead", title, lx - r + 12, ty + 2.4, 45)
        name = "click-one-press" if n == 1 else "click-before"
        x, y, w, h = find(name, "Check", "도서관 책 반납")
        p.lens(name, x + w / 2, y + h / 2, lx, cy, r, 42)
        p.ring(lx, cy, 11.6, n)
        p.cursor(lx + 5.2, cy + 5, 1.15)
        p.text("cap", f"<b>누르는 순간</b> &nbsp;{capt}", lx - 34, cy + r + 4, 68, "text-align:center")
        p.flow(f"M{lx + r + 5} {cy} L{rx - 4} {cy}")
        a = p.note(after, rx, ty, rw, 19.5, crop=(0, 101, 320, 164))
        p.cap(a, "결과", res)


def p5(p):
    p.head("끌어서 순서 바꾸기", "급한 일을 위로 올리고 싶을 때 써요. 바꾼 순서는 그날 목록에 그대로 남아요.")
    mw = 104
    mx = (W - mw) / 2
    m = p.note("drag-mid", mx, 64, mw, 18.5)
    p.mouse(mx + 7, 51, "drag", .8)
    p.text("lead", "끌기", mx + 14.5, 48.4, 45)
    x1, y1 = m(196, 248)
    _, y2 = m.el("RowTitle", "장보기 목록 적기")
    p.drag(x1, y1, x1, y2 + 3.5, 1.1)
    p.cursor(x1 + 5, y2 - 1, 1.15)
    p.cap(m, "끄는 동안", "살짝 작아져 따라와요. 자리가 비면 손을 떼세요.")

    crop, w = (0, 97, 232, 172), 62.5
    y = 64
    a = p.note("click-before", M, y, w, 24, crop, gap=5)
    tx, ty = a.el("RowTitle", "장보기 목록 적기")
    tx = a(164, 0)[0]
    p.svg.append(f'<circle cx="{tx}" cy="{ty}" r="2.1" fill="{MARK}"/>')
    p.cursor(tx, ty, .95)
    p.cap(a, "잡기", "옮길 일의 글자를 누른 채로 끌기 시작해요.")
    b = p.note("drag-after", W - M - w, y, w, 24, crop, gap=5)
    p.cap(b, "결과", "장보기가 두 번째로 올라왔어요.")
    cy = a.iy + a.h / 2
    p.flow(f"M{M + w + 3.5} {cy} H{mx - 4}")
    p.flow(f"M{mx + mw + 3.5} {cy} H{W - M - w - 4}")
    p.tip(M, 156, w, 36, "박스 말고 글자 쪽을 잡으세요. 누르기만 하고 떼면 아무 일도 없어요.", 1.4)
    p.tip(W - M - w, 156, w, 34, "체크한 일은 체크한 일끼리만 순서를 바꿀 수 있어요.", -1.4)


def p6(p):
    p.head("다른 날 보러 가기", "내일 할 일을 미리 적거나, 지난날을 다시 볼 때 써요. 가까운 날은 화살표, 먼 날은 달력이 편해요.")
    w, crop, foot = 85, (0, 0, 320, 58), 16.5
    hs = 2.56 + 58 * (85 - 3.2) / 320 + 4 + foot
    gap = (END - TOP - 3 * hs) / 2
    a = p.note("base", M, TOP, w, foot, crop, gap=4)
    tx, ty = a.el("Next")
    p.ring(tx, ty, 4)
    p.cursor(tx + 1.6, ty + 1.6, .95)
    p.cap(a, "", "<b>하루씩</b> 화살표를 한 번 누르면 다음 날로 가요. 왼쪽 화살표는 전날이에요.")
    b = p.note("next", M, TOP + hs + gap, w, foot, crop, gap=4)
    p.cap(b, "", "12월 24일이 됐어요. 오늘이 아닌 날에는 ‘오늘’이라고 안 나와요.")
    p.flow(f"M{M + w / 2} {a.end + 2} V{b.y - 2.2}")
    c = p.note("base", M, TOP + 2 * (hs + gap), w, foot, crop, gap=4)
    x, y, bw, bh = c.box("Title")
    a, b = c(x - 7, 8)
    p.svg.append(f'<rect x="{a}" y="{b}" width="{(bw + 14) * c.k}" height="{43 * c.k}" rx="{21.5 * c.k}" class="ring"/>')
    p.cursor(c(x + bw - 4, 0)[0], c(0, 34)[1], .8)
    p.cap(c, "", "<b>멀리</b> 날짜 글자를 한 번 누르면 달력이 열려요.")

    mw = 88
    mx = 117
    m = p.note("cal", mx, TOP, mw, 22.5)
    tx, ty = m.el("D2026-12-28-dot")
    p.ring(tx, ty, 5.6)
    p.cursor(tx + 2.2, ty + 2.2, .85)
    p.cap(m, "달력에서 고르기", "가고 싶은 날을 누르세요. 점은 안 끝낸 일이 있는 날, 빨간 날은 공휴일이에요.")
    cy = c.iy + c.h / 2
    p.flow(f"M{M + w + 3} {cy} H{mx - 3.5}")

    rx = 221
    rw = W - M - rx
    r = p.note("day28", rx, TOP, rw, 20, (74, 0, 172, 58))
    p.cap(r, "결과", "고른 날의 할 일이 나와요.")
    p.flow(f"M{mx + mw + 3} {r.iy + r.h / 2} H{rx - 3.5}")
    x, y, bw, bh = find("cal", "CalExtra")
    lx, ly, lr = rx + rw / 2, 117, 18.5
    p.lens("cal", x + bw / 2, y + bh / 2 - 6, lx, ly, lr, 104)
    b = ly + 6 * 2 * lr / 104
    p.svg.append(f'<rect x="{lx - 14.5}" y="{b - 5}" width="29" height="10" rx="5" fill="none" stroke="#fff" stroke-width="2.8"/><rect x="{lx - 14.5}" y="{b - 5}" width="29" height="10" rx="5" class="ring"/>')
    p.cursor(lx + 9, b + 3, 1)
    p.text("cap", "<b>오늘로 돌아오기</b><br>달력 아래 버튼을 누르세요.", rx - 3, 140, rw + 6, "text-align:center")
    p.tip(rx, 161, rw, 32, "위젯을 새로 켜면 늘 오늘부터 보여요.", 1.6)


def p7(p):
    p.head("할 일 고치기", "제목을 바꾸거나 태그, 마감일, 메모를 붙이고 싶을 때 써요. 여는 방법은 두 가지예요.")
    w = 62.5
    # 연필
    x, y, bw, bh = find("hover", "EditBtn", "수정", 1)
    lx, ly, r = M + w / 2, 66, 17
    p.lens("hover", x + bw / 2 + 6, y + bh / 2, lx, ly, r, 58)
    k = 2 * r / 58
    p.ring(lx - 6 * k, ly, 6.6)
    p.cursor(lx - 6 * k + 2.4, ly + 2.4, 1.05)
    p.text("cap", "<b>연필</b> &nbsp;할 일에 마우스를 올리면<br>나타나요. 한 번 누르세요.", M, 86, w, "text-align:center")
    # 우클릭
    c = p.note("hover", M, 105, w, 65, (40, 141, 176, 42))
    tx, ty = c(172, 163)
    p.square(tx, ty, 3.4)
    p.cursor(tx, ty, .75)
    p.mouse(M + w - 8, 148, "right", .85)
    mk = .228
    m = p.image("menu-day", M + 7, c.foot - 1, 166.4 * mk)
    p.oval(m, "Menu", "수정", pad=-.6)
    qx, qy = m.el("Menu", "수정")
    p.cursor(qx + 5, qy + 1, .75)
    p.text("cap", "<b>우클릭</b> &nbsp;메뉴에서 ‘수정’을 골라요.", M + 4, c.end - 12.5, w - 5, "font-size:11.5pt")

    ew = 93
    ex = 97
    e = p.note("edit", ex, TOP, ew, 8.5)
    p.flow(f"M{M + w + 3} {ly} H{ex - 3.5}")
    p.flow(f"M{M + w + 3} {qy} H{ex - 3.5}")

    tx = 205
    tw = W - M - tx

    def label(y, target, name, s):
        a, b = target
        p.text("lab", f"<b>{name}</b><br>{s}", tx, y - 3, tw)
        p.svg.append(f'<path d="M{tx - 2} {y} H{ex + ew + 4} L{ex + ew + 1} {b} H{a}" class="lead-line"/><circle cx="{a}" cy="{b}" r=".9" fill="#55524e"/>')

    x, y, bw, bh = e.box("Tag-개인")
    label(56, e(x + bw + 3, y + bh / 2), "태그", "하나만 고를 수 있어요. ‘태그 관리’에서<br>이름과 색을 바꿔요.")
    x, y, bw, bh = e.box("DueDate")
    label(84, e(x + bw + 3, y + bh / 2), "마감일", "달력에서 고르면 남은 날이 표시돼요. 할 일이 놓인 날짜는 안 바뀌어요.")
    x, y, bw, bh = e.box("EditMemo")
    label(116, e(x + bw - 8, y + bh / 2), "메모", "제목 아래에 세 줄까지 보여요.")
    p.oval(e, "EditSave", pad=1)
    sx, sy = e.el("EditSave")
    p.cursor(sx + 3, sy + 2, 1)
    r = p.note("edit-after", tx, 141, tw, 20, (0, 141, 320, 82))
    p.flow(f"M{ex + ew + 2.5} {sy} H{tx - 3.5}")
    p.cap(r, "저장한 뒤", "태그, 남은 날, 메모가 함께 보여요.")


def p8(p):
    p.head("날마다 하는 일 반복하기", "물 마시기나 단어 외우기처럼 되풀이하는 일을 한 번만 적어 두고 쓰세요.")
    w = 62.5
    x, y, bw, bh = find("repeat-edit", "Kind-daily")
    a = p.note("repeat-edit", M, TOP, w, 29, (14, y - 34, 172, 66), gap=5)
    p.oval(a, "Kind-daily", pad=.5)
    tx, ty = a.el("Kind-daily")
    p.cursor(tx + 2, ty + 2, 1)
    p.cap(a, "정하기", "수정 창에서 ‘매일’을 골라요. 평일(공휴일 빼고)이나 원하는 요일만 골라도 돼요.")
    nw = 88
    x1, x2 = 93, W - M - nw
    b = p.note("repeat-today", x1, TOP, nw, 19)
    tx, ty = b.el("Check", "물 많이 마시기")
    p.ring(tx, ty, 4)
    p.cursor(tx + 1.8, ty + 1.8, .8)
    p.cap(b, "오늘", "다 마셨으니 한 번 눌러 체크했어요.")
    c = p.note("repeat-next", x2, TOP, nw, 19)
    p.cap(c, "내일", "같은 일이 체크 안 된 채로 새로 나와요.")
    p.flow(f"M{M + w + 3} {a.iy + a.h / 2} H{x1 - 3.5}")
    p.flow(f"M{x1 + nw + 2} {ty} H{x2 - 2.5}")
    # 이 날만 / 이후 모두
    q = p.note("repeat-ask", M, 127, w, 25, (20, 121, 280, 88))
    p.cap(q, "고치거나 지울 때", "이 날 하루만 할지, 앞으로 모두 할지 물어봐요.")
    p.tip(x1, 173.5, W - M - x1, 22, "끝나는 날을 정하면 옆에 ‘D-day 표시’가 생겨요. 켜 두면 며칠 남았는지 목록에 보여요.", 1)


def p9(p):
    p.head("‘언젠가’에 모아 두고 오늘로 꺼내기", "언제 할지 못 정한 일은 ‘언젠가’ 탭에 적어 두세요. 할 마음이 생긴 날 오늘로 보내면 돼요.")
    w = 118
    a = p.note("someday", M, TOP, w, 17.5)
    tx, ty = a(152, a.box("RowTitle", "사진 정리하기")[1] + 11)
    p.square(tx, ty, 4)
    p.cursor(tx, ty, 1)
    m = p.image("menu-someday", tx + 5, ty + 3, 166.4 * a.k)
    p.oval(m, "Menu", "오늘 할 일로 보내기", pad=-.4)
    qx, qy = m.el("Menu", "오늘 할 일로 보내기")
    p.cursor(qx + 17, qy + 1.6, 1.1)
    p.mouse(tx + 22, ty - 2.6, "right", .62)
    p.cap(a, "보낼 일 고르기", "할 일을 우클릭하고 ‘오늘 할 일로 보내기’를 누르세요.")
    bw = 76
    bx = 150
    b = p.note("someday-after", bx, 62, bw, 24)
    p.flow(f"M{M + w + 3} {qy} H{bx - 3.5}")
    p.cap(b, "결과", "‘날짜별’ 탭의 오늘 목록 맨 끝에 들어갔어요.")
    tx = 234
    p.tip(tx, 62, W - M - tx, 47, "잘못 보냈다면 아래에 잠깐 뜨는 ‘실행 취소’를 누르세요.", 1.6)
    p.tip(tx, 121, W - M - tx, 47, "거꾸로도 돼요. 오늘 할 일을 우클릭하면 ‘언젠가로 보내기’가 있어요.", -1.3)


def p10(p):
    p.head("못 끝낸 일 가져오고, 끝낸 일 되돌리기", "어제 다 못 한 일을 오늘 이어서 하거나, 실수로 체크한 일을 되살릴 때 써요.")
    w1, w2 = 106, 82
    x2 = M + w1 + 13
    a = p.note("late", M, TOP, w1, 17, (0, 100, 320, 93))
    p.oval(a, "Bring", pad=1)
    tx, ty = a.el("Bring")
    p.cursor(tx + 5, ty + 2.6, .85)
    p.cap(a, "가져오기", "목록 맨 위의 ‘오늘로 가져오기’를 한 번 누르면")
    b = p.note("late-after", x2, TOP, w2, 16.5, (0, 262, 320, 126))
    p.flow(f"M{M + w1 + 2.5} {ty} H{x2 - 3}")
    p.cap(b, "", "오늘 목록 끝으로 옮겨져요. 잘못 눌렀으면 ‘실행 취소’를 누르세요.")
    y = 114
    c = p.note("done", M, y, w1, 17.5, (0, 58, 320, 158), gap=7)
    tx, ty = c.el("Check", "치과 예약")
    p.ring(tx, ty, 4.6)
    p.cursor(tx + 2, ty + 2, .9)
    p.cap(c, "되돌리기", "‘완료’ 탭을 열고 박스를 한 번 누르면")
    d = p.note("done-back", x2, y, w2, 17, (0, 0, 320, 187))
    p.flow(f"M{M + w1 + 2.5} {ty} H{x2 - 3}")
    p.cap(d, "", "체크가 풀리고, 원래 있던 날로 돌아가요.")
    tx = x2 + w2 + 9
    tw = W - M - tx
    p.tip(tx, 50, tw, 47, "못 끝낸 일은 저절로 넘어오지 않아요. 이어서 할 때만 가져오세요.", 1.5)
    p.tip(tx, 122, tw, 47, "완료 탭에는 최근 30일 것만 보여요. 더 오래된 일은 ‘더 보기’를 누르세요.", -1.4)


def p11(p):
    p.head("내 책상에 맞게 꾸미기", "바탕화면과 어울리는 색을 고르고, 자리와 크기를 편하게 맞춰 보세요.")
    w = 96
    a = p.note("set", M, TOP, w, 22)
    p.ring(*a.el("Gear"), 5.4)
    gx, gy = a.el("Gear")
    p.cursor(gx + 1.8, gy + 1.8, 1.05)
    x, y, bw, bh = a.box("Slider")
    s1, s2 = a(x + 10, y + bh / 2), a(x + bw * .5, y + bh / 2)
    p.drag(*s1, s2[0], s2[1], 1)
    p.cursor(s2[0] + 5.5, s2[1], 1)
    p.cap(a, "색과 투명도", "톱니를 누르고 색을 고르세요. 투명도는 동그란 손잡이를 옆으로 끌어서 맞춰요.")

    # 투명도 비교: 뒤에 글이 적힌 종이를 깔고 그 위에 위젯을 올린다
    px = 126
    pw = W - M - px
    p.sheet(px, TOP, pw, 84, "#FBFAF7", 0, .5)
    words = "종강 모임 준비 메모. 장소는 학교 앞, 시간은 저녁 여섯 시. 참석하는 사람은 스무 명쯤. 케이크와 음료를 미리 주문하고, 사진 찍을 자리도 정해 둔다. 비가 오면 실내로 옮긴다. "
    p.text("print", words * 5, px + 5, TOP + 3, pw - 10, "height:76mm;overflow:hidden")
    iw = 66
    i1, i2 = px + 7, px + pw - 7 - iw
    for ix, name in ((i1, "click-before"), (i2, "clear50")):
        p.image(name, ix, TOP + 6.5, iw)
    p.text("cap", "<b>투명도 0%</b>", i1, 134.5, iw, "text-align:center")
    p.text("cap", "<b>투명도 50%</b> &nbsp;글자는 또렷해요.", i2 - 3, 134.5, iw + 6, "text-align:center")

    y, s = 148, 34
    b = p.note("click-before", px, y, s, 1.6, curl=.5)
    bx, by = b(252, 30)
    p.drag(bx, by, bx + 13, by - 4, .85)
    p.cursor(bx + 16, by - 4.5, .85)
    p.text("cap", "<b>옮기기</b><br>날짜가 있는<br>윗부분을 끌어요.", px + s + 5, y + 16, 37)
    x2 = px + 80
    c = p.note("click-before", x2, y, s, 1.6, curl=.5)
    ex, ey = c(319, 329)
    p.drag(ex, ey, ex + 7, ey + 5, .85)
    p.cursor(ex + 8, ey + 4.5, .75)
    p.text("cap", "<b>크기 바꾸기</b><br>모서리나 가장자리를<br>끌어요.", x2 + s + 5, y + 8, 38)


def p12(p):
    p.head("사라진 위젯 다시 꺼내기", "창을 닫아도 위젯은 꺼지지 않아요. 화면 오른쪽 아래, 시계 옆에 숨어서 기다리고 있어요.")
    w = 62.5
    a = p.note("cover", M, 60, w, 23)
    p.mouse(M + 7, 47, "one", .8)
    p.text("lead", "한 번 클릭", M + 14.5, 44.4, 45)
    tx, ty = a.el("Close")
    p.ring(tx, ty, 3.6)
    p.cursor(tx + 1.2, ty + 1.2, .95)
    p.cap(a, "닫기", "오른쪽 위 X를 누르면 숨어요. Alt+F4도 돼요.")

    # 작업 표시줄은 사람마다 달라서 그림으로 보여준다
    x, y, w2 = 92, TOP, 113
    p.sheet(x, y, w2, END - TOP, "#F6F6F4", 0, .9)
    bx, bw, by = x + 6, w2 - 12, y + 93
    p.svg.append(f'<rect x="{bx}" y="{y + 13}" width="{bw}" height="94" rx="2" fill="#dde2e6"/><path d="M{bx} {by}H{bx + bw}V{by + 12}a2 2 0 0 1-2 2H{bx + 2}a2 2 0 0 1-2-2Z" fill="#fff"/><path d="M{bx} {by}H{bx + bw}" stroke="#c4c8cb" stroke-width=".3"/>')
    ux = bx + 50
    p.svg.append(f'<path d="M{ux - 2.6} {by + 8.4}L{ux} {by + 5.8}L{ux + 2.6} {by + 8.4}" fill="none" stroke="#333" stroke-width=".9" stroke-linecap="round" stroke-linejoin="round"/>')
    for k, t in enumerate(("오후 12:00", "2026-12-23")):
        p.svg.append(f'<text x="{bx + bw - 4}" y="{by + 6 + k * 5}" text-anchor="end" class="clock">{t}</text>')
    p.svg.append(f'<rect x="{ux - 32}" y="{by - 66}" width="64" height="58" rx="3" fill="#fff" stroke="#c4c8cb" stroke-width=".3"/>')
    for i, j in ((0, 0), (1, 0), (2, 0), (2, 1)):
        p.svg.append(f'<rect x="{ux - 24.5 + i * 20}" y="{by - 58 + j * 24}" width="9" height="9" rx="1.8" fill="#d5d8da"/>')
    iy = by - 29.5
    p.svg.append(f'<image href="../icon.png" x="{ux - 8}" y="{iy - 8}" width="16" height="16"/>')
    p.ring(ux, iy, 12.5)
    p.cursor(ux + 6, iy + 5, 1.4)
    p.ring(ux, by + 7, 4.6)
    p.svg.append(f'<text x="{ux - 12.5}" y="{by + 10}" class="num">1</text><text x="{ux - 21.5}" y="{iy + 3}" class="num">2</text>')
    p.text("cap", "<b>꺼내기</b><br>시계 옆의 꺾쇠 표시를 누르고(1), 나온 상자에서<br>노란 아이콘을 한 번 누르세요(2).<br>다른 아이콘은 컴퓨터마다 달라요.", x + 8, y + 113, w2 - 14)
    p.flow(f"M{M + w + 3} 104 H{x - 3.5}")

    rx = 219
    rw = W - M - rx
    p.sheet(rx, TOP, rw, 84, AMBER, 0, .9)
    p.mouse(rx + 9, 63, "right", .85)
    p.text("cap", "<b>아이콘 우클릭 메뉴</b>", rx + 17, 60, rw - 18)
    p.text("cap", "<b>숨기기 / 열기</b><br><b>항상 위에 표시</b><br>다른 창에 안 가려져요.<br><b>윈도우 시작 시 자동 실행</b><br>컴퓨터를 켜면 같이 떠요.<br><b>종료</b><br>완전히 꺼요.", rx + 6, 74, rw - 9, "font-size:11.5pt")
    p.tip(rx, 143, rw, 48, "시작 메뉴에서 ‘할 일 메모’를 다시 눌러도 숨은 위젯이 나와요. 적어 둔 일은 그대로 있어요.", 1.5)


def p13(p):
    p.head("한 장으로 보기", "자주 쓰는 동작만 모았어요. 이 쪽만 뽑아서 책상에 붙여 두어도 좋아요.")
    w = 118
    p.sheet(M, TOP, w, END - TOP, BODY, 0, 1.2, (13, HEAD))
    p.text("lead", "날마다 쓰는 네 가지", M + 7, TOP + 2, w)
    rows = (("add", "할 일 추가", "맨 아래 칸에 적고 Enter"), ("one", "완료", "박스를 한 번 클릭"), ("two", "중요 표시", "박스를 더블클릭"), ("drag", "순서 바꾸기", "글자를 잡고 위아래로 끌기"))
    for i, (kind, a, b) in enumerate(rows):
        y = TOP + 31 + i * 30
        if kind == "add":
            p.key(M + 8, y - 5, "Enter", 17, 10)
        else:
            p.mouse(M + 17, y + (1 if kind != "drag" else -2), kind, 1.15)
        p.text("lead", a, M + 33, y - 9.5, 80, "font-size:31pt")
        p.text("cap", b, M + 33.5, y + 1.8, 80, "font-size:13pt")

    x0 = M + w + 8
    x1 = W - M
    big, small, g = 78, 0, 6
    small = x1 - x0 - big - g
    h = (END - TOP - 2 * g) / 3

    def memo(x, y, w, color, title, s, art=None):
        p.sheet(x, y, w, h, color, 0, .8)
        p.text("lead", title, x + 6, y + 4.5, w - 8)
        p.text("cap", s, x + 6, y + 16.5, w - (26 if art else 10))
        if art:
            p.mouse(x + w - 12, y + 25, art, 1)

    y = [TOP + i * (h + g) for i in range(3)]
    memo(x0, y[0], big, BODY, "다른 날 보기", "하루씩은 화살표, 먼 날은 날짜 글자를 눌러 달력에서", "one")
    memo(x0 + big + g, y[0], small, SKY, "고치기", "할 일을 우클릭하고 ‘수정’", "right")
    memo(x0, y[1], small, SKY, "창 닫기", "오른쪽 위 X. 시계 옆에 숨어요.", "one")
    memo(x0 + small + g, y[1], big, BODY, "언젠가에서 오늘로", "언젠가 탭에서 우클릭하고 ‘오늘 할 일로 보내기’", "right")
    memo(x0, y[2], big, BODY, "옮기기와 크기 조절", "윗부분을 끌면 옮겨지고, 가장자리를 끌면 크기가 바뀌어요.", "drag")
    memo(x0 + big + g, y[2], small, SKY, "색과 투명도", "오른쪽 아래 톱니를 한 번 클릭", "one")


PAGES = {n: globals()[f"p{n}"] for n in range(1, 14)}


def draw(n):
    p = Page(n)
    PAGES[n](p)
    return p.render()


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    want = [int(a) for a in sys.argv[1:]] or sorted(PAGES)
    with ProcessPoolExecutor(min(6, len(want))) as pool:
        parts = list(pool.map(draw, want))
    page = OUT / "manual.html"
    page.write_text(f'<!doctype html><html lang="ko"><meta charset="utf-8"><title>할 일 메모 사용법</title><style>{CSS}</style><body>{DEFS}{"".join(parts)}</body></html>', "utf-8")
    whole = len(want) == len(PAGES)
    pdf = OUT / ("할일메모_사용법.pdf" if whole else "미리보기.pdf")
    edge = next(p for p in (Path(os.environ[v]) / "Microsoft/Edge/Application/msedge.exe" for v in ("ProgramFiles(x86)", "ProgramFiles")) if p.exists())
    subprocess.run([str(edge), "--headless=new", "--disable-gpu", "--no-first-run", f"--user-data-dir={OUT / 'edge'}", "--no-pdf-header-footer", "--virtual-time-budget=10000", f"--print-to-pdf={pdf}", page.as_uri()], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=100)
    import pymupdf
    doc = pymupdf.open(pdf)
    print(pdf.name, len(doc), "쪽", round(pdf.stat().st_size / 1e6, 2), "MB")
    assert len(doc) == len(want), "쪽 수가 다르다"
    for i, pg in enumerate(doc):
        pg.get_pixmap(dpi=150).save(OUT / f"page{want[i]:02}.png")
    if whole:
        shutil.copy(pdf, ROOT / pdf.name)


if __name__ == "__main__":
    main()
