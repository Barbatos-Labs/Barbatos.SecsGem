# Khai báo một máy

HOST chỉ hỏi được những gì máy có. Chọn một máy rồi mở trang **Máy**: mỗi loại là một bảng, và **Thêm dòng**
tạo một mục mới. Tài liệu của máy thật cũng có đúng các bảng này, nên chép số từ đó sang là được.

![Trang Máy, với các biến của một máy khắc](machine.png)

## Các bảng

| Bảng | Là gì | Tên gọi khác |
| --- | --- | --- |
| **Biến** | Những gì máy cho biết được: áp suất, mã lô | SVID và DVID, gọi chung là VID |
| **Hằng số** | Những gì đặt được trên máy | ECID |
| **Event** | Những gì máy báo khi có việc xảy ra | CEID |
| **Report** | Các biến được gửi cùng nhau | RPTID |
| **Alarm** | Sự cố, kèm theo một câu mô tả | ALID |
| **Lệnh** | Những gì HOST ra lệnh được | RCMD |

- **Chỉ kèm event** dành cho biến chỉ có nghĩa khi một event xảy ra, ví dụ mã của lô vừa chạy xong. Lúc khác
  HOST không hỏi được biến này.
- **CEID khi báo** và **CEID khi hết** làm cho alarm đi kèm với một event.
- **Chỉ khi remote** dành cho lệnh mà máy chỉ nhận khi HOST đang điều khiển.
- Tham số của lệnh viết như `LOTID:Ascii, QTY:U4`: tên, rồi tới kiểu của giá trị.

Mấy dấu chấm ở đầu dòng là chỗ để nắm và kéo dòng đó. Thả một biến lên một event hoặc một report thì biến được gửi
kèm. Thả biến xuống chỗ trống của bảng **Report** thì có một report mới. Thả một event lên một alarm thì Studio hỏi
event đó đi với lúc alarm bật hay lúc tắt. Kéo sang bản vẽ thì dòng đó thành một bước, xem
[Tự vẽ một kịch bản](draw.md#kéo-thả).

Dòng màu đỏ là dòng còn thiếu, hoặc có số trùng với dòng khác. Sửa xong thì nó mới được ghi nhận.

## Các phần ghép lại thế nào?

Event cho biết có việc vừa xảy ra, còn report cho biết các giá trị lúc đó. HOST ghép hai thứ này lại trước khi
chạy lô đầu tiên:

1. **Định nghĩa report** nói report gồm những biến nào.
2. **Gắn report vào event** nói report nào đi kèm event nào.
3. **Bật/tắt event** bật các event lên. Event nào đang tắt thì máy không báo.

Report nào đã có sẵn trong bảng **Report** thì không cần bước đầu tiên.

## Máy và link của nó

Chọn chính cái máy để đặt tên, chọn loại, và ghi những gì máy trả lời khi được hỏi nó là ai: **Model (MDLN)**
và **Phiên bản (SOFTREV)**. Loại máy chỉ thay đổi hình dáng trên mặt bằng.

Chọn link của máy để sửa **Device id**, hai đầu phải giống nhau, và các timer từ T3 tới T8, tính bằng giây.
**Độ trễ** là thời gian một bản tin đi trên đường.

## Thêm máy

Dấu cộng cạnh **Máy và HOST** thêm một máy cùng với link của nó. Mỗi máy có một link, đúng như HSMS-SS yêu
cầu, còn HOST có một link tới mỗi máy của mình. Tất cả nói chuyện cùng lúc được.
