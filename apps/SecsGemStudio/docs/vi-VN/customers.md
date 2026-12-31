# Khách hàng và gói

Hai khách hàng cần cùng một việc nhưng dùng số khác nhau. Nhà máy này gọi lệnh là START, nhà máy kia gọi là
PP-START. Không cần chép project ra cho từng khách: một khách hàng chỉ gồm những chỗ khác của họ.

![Trang Khách hàng, với những chỗ khác của một khách](customers.png)

## Làm việc theo một khách hàng

1. Ở trang **Khách hàng**, bấm **Thêm khách hàng** rồi đặt tên.
2. Chọn khách này ở góc trên bên phải, trong danh sách lúc đầu ghi **Chung cho mọi khách**.
3. Sửa những chỗ khác: CEID, tên lệnh, timer, một ô của một bước. Chỉ riêng khách này thay đổi, và chỗ đó có
   dấu hồng.
4. Chạy kịch bản. Nó chạy đúng theo khách này.

Có một dòng phía trên bản vẽ cho biết bạn đang xem project theo khách nào. Tên, ghi chú, vị trí, và những gì
bạn thêm hay xóa thì chung cho mọi khách.

## Xem khác nhau ở đâu

Trang **Khách hàng** liệt kê tất cả, bên cạnh là giá trị của bản chung. **Tới đó** chỉ chỗ, còn **Dùng bản
chung** bỏ điểm khác đó đi.

## Đưa cho người khác

**Xuất gói…** ghi ra một tệp `.sgspkg` chứa project đúng như đang xem. Nếu bạn đang xem theo một khách hàng
thì trong đó là giá trị của khách này, và không có khách nào khác, kể cả tên.

Người nhận mở bằng **Mở gói**, hoặc bấm đúp vào tệp. Từ đó nó là project của riêng họ, và chưa được lưu ở đâu
cho tới khi họ lưu.
