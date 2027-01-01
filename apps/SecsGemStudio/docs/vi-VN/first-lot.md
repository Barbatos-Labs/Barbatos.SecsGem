# Mười phút đầu tiên

Trang đầu của Studio có ba bài học ngắn và ba nhà máy mẫu, cái nào cũng có một hướng dẫn đi kèm. Hướng dẫn nói phải
làm gì, chỉ chỗ, và tự biết khi nào bạn đã làm xong. Trang này dành cho ai muốn biết trước mình sắp gặp những gì.

## Chạy ba lô đầu tiên

1. Mở Studio rồi chọn **Lô đầu tiên** ở trang đầu.
2. Bấm **Chạy** ở phía trên, hoặc F5.
3. Xem các bản tin chạy dọc theo dây cáp. Sau vài giây, thanh phía trên báo **Đạt**.

Những gì vừa xảy ra: HOST kết nối tới một máy khắc, cho máy biết HOST muốn được báo những event nào, rồi gửi
lệnh START. Máy chạy lô và báo về hai lần: một lần khi bắt đầu, một lần khi xong. HOST lặp lại từ START cho lô
thứ hai và thứ ba.

## Đọc những gì đã đi trên đường truyền

Trang **Trace** có một dòng cho mỗi bản tin. Chọn một dòng thì nội dung của nó hiện bên cạnh, viết bằng SML.
Đây là các bản tin của lô đầu tiên, theo đúng thứ tự. Hai lô sau chỉ cần hai dòng cuối:

| Bản tin | Từ | Ý nghĩa |
| --- | --- | --- |
| S1F13, S1F14 | cả hai | “Ta nói chuyện nhé.” “Được.” |
| S1F17, S1F18 | HOST, máy | “Hãy on-line.” “Đã on-line.” |
| S2F33, S2F34 | HOST, máy | “Report này gồm những dữ liệu sau.” |
| S2F35, S2F36 | HOST, máy | “Gửi report này kèm theo event kia.” |
| S2F37, S2F38 | HOST, máy | “Từ giờ hãy báo cho tôi các event này.” |
| S2F41, S2F42 | HOST, máy | “START.” “Tôi sẽ làm.” |
| S6F11, S6F12 | máy, HOST | “Việc này vừa xảy ra.” “Đã nhận.” |

Bản tin thứ hai trong mỗi cặp là câu trả lời: cùng stream, function lớn hơn một.

## Đi từng bước

F10 chạy đúng một bước rồi dừng đồng hồ. Không timer nào hết giờ trong lúc bạn đang đọc. F6 cho phần còn lại
chạy tiếp, còn Shift+F5 kết thúc lần chạy.

## Sửa thử một chỗ

1. Chọn bước **Khi nhận lệnh từ xa**. Đó là việc máy làm khi nhận START.
2. Trong **Chi tiết** ở cột phải, sửa **HCACK** từ 4 thành 2: “Bây giờ tôi không làm được.”
3. Chạy lại. Kịch bản không đạt, và dòng cuối của trace cho biết lý do.
4. Bấm Ctrl+Z cho tới khi **HCACK** trở lại 4.

## Tiếp theo

Mọi mẫu đều nằm ở trang đầu, và sau nút **?** ở góc trên bên phải. Còn hai bài học nữa: hai máy với một alarm xảy ra
giữa chừng, và chuyện gì xảy ra [khi đường truyền có sự cố](faults.md). Muốn xem cả một nhà máy làm việc thì mở
[một trong ba nhà máy mẫu](line.md#xem-một-nhà-máy-trước). Sau đó, hãy [tự vẽ một kịch bản](draw.md).
