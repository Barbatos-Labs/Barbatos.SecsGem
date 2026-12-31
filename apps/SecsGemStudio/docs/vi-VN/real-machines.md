# Máy thật

Studio có thể đóng vai HOST để làm việc với một máy thật, hoặc đóng vai máy để làm việc với MES thật của bạn.
Việc này đi qua TCP, và chỉ khi có người cho phép.

> **Máy thật nhận lệnh nào là thi hành lệnh đó.** Hãy thử kịch bản bằng cáp trong bộ nhớ trước. Bảo đảm rằng
> máy được phép dùng, và không có ai đang làm việc ở máy.

## Chuẩn bị

1. Chọn link. Đánh dấu **Qua TCP, tới bên ngoài Studio**, rồi ghi **Địa chỉ** và **Port**. Đó là địa chỉ và
   port của bên chờ kết nối. Ở phần lớn nhà máy, bên chờ là máy.
2. Chọn đầu nào là thật rồi đánh dấu **Nằm ngoài Studio**. Studio chỉ đóng vai đầu còn lại.
3. Xem lại **Device id**, các timer, và ai chủ động kết nối: **HOST chủ động nối, máy chờ** là cách thường
   gặp.
4. Xem trang **Vấn đề**. Bước nào mà đầu thật phải tự làm, như **Phát event**, sẽ có lỗi
   [SGS2015](errors.md#sgs2015): hãy bỏ qua hoặc xóa bước đó.

## Cho phép

Khi kịch bản đi ra ngoài Studio, phía trên có công tắc **Máy thật**. Hãy bật nó lên. Studio hiện mọi địa chỉ
sẽ kết nối tới, rồi hỏi bạn. Sau đó chạy kịch bản.

Công tắc này tự tắt khi có địa chỉ khác, khi mở project khác, và mỗi khi đóng Studio. Tắt nó đi thì kết nối
cũng kết thúc. AI agent không bật được công tắc này, build server cũng vậy.

## Có gì khác?

- Một giây là một giây thật: tốc độ luôn là 1×, dù danh sách đang chọn gì.
- **Tạm dừng** chỉ dừng các bước. Máy vẫn chạy tiếp.
- Mặt bằng chỉ cho biết đầu bên kia có đó hay không. Bên trong nó thế nào thì chỉ nó biết.

## Nếu không kết nối được

| Bạn thấy gì | Hãy xem lại |
| --- | --- |
| [SGS3002](errors.md#sgs3002) | **Máy thật** đang tắt |
| [SGS3015](errors.md#sgs3015) | Địa chỉ, port, tường lửa, và chương trình bên kia có đang chạy không |
| Đã kết nối nhưng không bao giờ được chọn | Có HOST khác đang kết nối: mỗi máy chỉ nhận một HOST một lúc |
| Trace có S9F1 | **Device id** của hai đầu khác nhau |
| Studio là bên chờ kết nối | Địa chỉ phải là của máy tính này, hoặc 0.0.0.0 cho tất cả, và Windows phải cho bên ngoài kết nối vào |
