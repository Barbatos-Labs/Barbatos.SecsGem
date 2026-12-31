# Tự vẽ một kịch bản

Trang này đi từ một project trống tới một lô do HOST ra lệnh chạy và máy chạy xong. Mất khoảng năm phút, và
mọi chữ ở đây đều đúng như chữ trên cửa sổ.

## Một project có một máy

1. Chọn **Tạo project mới** ở trang đầu. Có sẵn một HOST tên là MES, và một kịch bản chỉ có một bước, **Bắt
   đầu**.
2. Ở trang **Project** bên trái, bấm dấu cộng cạnh **Máy và HOST**. Máy mới hiện ngay trên mặt bằng, có sẵn
   link tới MES. Máy đã biết hai lệnh START và STOP, cùng hai event 101 ProcessStart và 102 ProcessEnd.

## Việc của HOST

Chọn bước **Bắt đầu** trong bản vẽ. Sau đó, ở trang **Các bước** bên trái, bấm đúp lần lượt vào các bước dưới
đây. Mỗi bước sẽ đứng sau bước đang chọn và được nối sẵn dây:

1. **Kết nối**
2. **Thiết lập giao tiếp**
3. **Bật/tắt event**. Không chọn event nào nghĩa là bật tất cả.
4. **Gửi lệnh từ xa**. Trong **Chi tiết** ở cột phải, chọn START ở ô **Lệnh (RCMD)**.
5. **Chờ event**. Chọn 102 ProcessEnd ở ô **Event (CEID)**.
6. **Đạt**

## Việc của máy

Bấm vào chỗ trống trong bản vẽ để không còn bước nào đang chọn. Rồi bấm đúp:

1. **Khi nhận lệnh từ xa**, với START ở ô **Lệnh (RCMD)**. Mỗi lần START tới, một nhánh riêng bắt đầu từ đây.
2. **Chờ một lúc**, với **Số giây** là 3. Đây là lúc máy đang làm việc.
3. **Phát event**, với 102 ProcessEnd ở ô **Event (CEID)**

Bây giờ bấm **Chạy**. HOST gửi START, máy trả lời, làm việc trong ba giây rồi báo đã xong, và kịch bản
**Đạt**.

## Studio nói gì về kịch bản này?

Trang **Vấn đề** có một dòng, [SGS2003](errors.md#sgs2003): khi hết giờ sẽ không có gì xảy ra. HOST chờ
ProcessEnd, nhưng chưa ai nói phải làm gì nếu nó không bao giờ tới. Vậy thì ta nói:

1. Kéo dây từ cổng **Hết giờ** của bước **Chờ event** ra chỗ trống rồi thả. Studio hỏi bước tiếp theo là gì.
2. Chọn **Không đạt** rồi ghi **Lý do**, ví dụ “ProcessEnd không tới”.

Muốn thấy chuyện đó xảy ra, hãy chọn **Phát event**, đánh dấu **Bỏ qua bước này** rồi chạy lại. Sau 60 giây mô
phỏng, kịch bản không đạt, và lý do của bạn nằm ở dòng cuối. Chọn tốc độ 20× thì chỉ mất ba giây.

## Cổng và dây

Dây đi từ cổng bên phải của một bước tới cổng bên trái của bước sau. Màu cho biết cái gì đi qua dây:

| Màu | Cái gì đi qua |
| --- | --- |
| trắng | Đường đi: bước nào tiếp theo |
| tím | Một máy |
| cam | Một bản tin |
| xanh lá | Một giá trị |

Chỗ nào nối không hợp lý thì dây không dính, và Studio nói lý do trước khi bạn thả chuột. Bước nào đã chọn máy
trong **Chi tiết** thì không cần dây tím. Bấm vào một dây để chọn, rồi bấm Delete để bỏ nó đi. Khi có nhiều bước cùng nói về một máy, dùng một bước **Máy** nối tới
tất cả sẽ đỡ việc hơn: muốn đổi máy thì chỉ sửa một chỗ.

## Giá trị có tên

Mã lô thường cần ở nhiều chỗ. Hãy đặt tên cho nó: chọn kịch bản ở trang **Project** rồi thêm một dòng ở mục
**Biến của kịch bản**, ví dụ `lot` với giá trị LOT-001. Từ đó, gõ `$lot` ở ô nào thì ô đó nhận giá trị này.
**Đặt biến** giữ lại một giá trị có được trong lúc chạy, ví dụ lấy từ một report.

## Nhiều việc cùng lúc

- **Chia nhánh song song** đi nhiều ngả cùng lúc, còn **Chờ các nhánh** chỉ đi tiếp khi mọi nhánh đã tới.
- **Khi có event**, **Khi có alarm** và **Khi nhận lệnh từ xa** mở một nhánh riêng mỗi khi việc đó xảy ra.
- **Chạy kịch bản khác** chạy một kịch bản khác của project. Phần nào nhiều kịch bản cùng cần thì chỉ vẽ một
  lần.

## Mọi bản tin khác

Trang **Bản tin** có mọi bản tin của các tiêu chuẩn, kèm ví dụ bằng SML. **Thêm vào kịch bản** biến nó thành
một bước **Gửi bản tin**, và nội dung sửa được ngay tại đó. **Khi nhận bản tin** và **Trả lời** là phía bên
kia.
