# Ý nghĩa các mã lỗi

Project có chỗ nào chưa ổn thì trang **Vấn đề** liệt kê, kèm một mã. Bấm vào dòng thì tới đúng chỗ đó. Bấm vào
mã thì tới trang này.

Lỗi thì phải sửa xong mới chạy được kịch bản. Cảnh báo thì không chặn: nó cho biết có chỗ có thể chưa đúng ý
bạn. Mã không bao giờ đổi và giống nhau ở mọi ngôn ngữ, nên cứ dùng nó để tra cứu hoặc gửi cho người khác.

## Những thay đổi Studio không thực hiện

### SGS0001

Project đã được sửa sau lần xem cuối. AI agent gặp mã này khi bạn sửa trước nó. Agent phải đọc lại project rồi
gửi lại thay đổi.

### SGS0002

Đã có mục mang mã định danh này. Hãy dùng mã khác, hoặc sửa mục đang có.

### SGS0003

Thứ cần sửa không có trong project. Có thể nó đã bị xóa, hoặc mã định danh viết sai.

### SGS0004

Tên cần từ 1 đến 120 ký tự, trên một dòng, và không được để trống.

### SGS0005

Hai cổng mang hai thứ khác nhau: cổng trắng là đường đi, tím là máy, cam là bản tin, xanh lá là giá trị. Hãy
nối hai cổng cùng màu.

### SGS0006

Cổng này chỉ nhận một dây và đã có dây rồi. Hãy gỡ dây cũ trước. Trên cửa sổ, dây mới tự thay cho dây cũ.

### SGS0007

Loại bước này không có cổng mang tên đó. Hãy xem các cổng của bước trên bản vẽ.

### SGS0008

Dây đi từ bước này sang bước khác, không quay về chính nó. Muốn lặp lại thì dùng bước **Lặp lại**.

### SGS0009

Muốn tính giá trị này thì phải biết trước chính nó. Hãy gỡ một dây khỏi vòng tròn đó.

### SGS0010

Không có loại bước này. Trang **Các bước** có đủ các loại.

### SGS0011

Một bước không đổi sang loại khác được. Hãy xóa nó rồi thêm bước bạn cần.

### SGS0012

Không còn gì để hoàn tác hoặc làm lại.

### SGS0013

Hãy mở một project, hoặc tạo project mới.

### SGS0014

Mã định danh gồm 1 đến 64 chữ thường không dấu, chữ số và dấu gạch nối, ví dụ `lot-start`, và không có gạch
nối ở hai đầu.

### SGS0015

Hai biến của kịch bản trùng tên, nên không biết `$tên` là biến nào. Hãy đổi tên một biến.

### SGS0016

Nếu sửa như vậy, hai mục của máy sẽ có cùng một số hoặc tên đối với khách hàng này. Hãy chọn số mà khách này
chưa dùng.

## Link

### SGS1001

Mỗi máy chỉ có một link, vì HSMS-SS chỉ cho phép một HOST một lúc. Hãy xóa các link còn lại.

### SGS1002

*Cảnh báo.* Hai đầu có **Device id** khác nhau, nên máy trả lời mọi bản tin bằng S9F1. Chọn link rồi sửa cho
giống nhau, trừ khi đây chính là điều bạn muốn cho thấy.

### SGS1003

Cả hai đầu cùng chủ động nối, hoặc cùng chờ. Cần một bên nối, một bên chờ. Thường là **HOST chủ động nối, máy
chờ**.

### SGS1004

Link có một đầu là HOST, đầu kia là máy. Ở đây có một đầu không đúng loại, hoặc không có trong project.

### SGS1005

Các timer không hợp với nhau. T8 phải ngắn hơn T3, T3 phải dài hơn T6, còn Linktest bằng 0 hoặc dài hơn T6.
Tất cả đều phải lớn hơn 0.

### SGS1006

Địa chỉ phải là địa chỉ IP, ví dụ 192.0.2.10, còn port là số từ 1 đến 65535.

### SGS1007

Có một đầu nằm ngoài Studio, mà cáp trong bộ nhớ không ra tới đó. Chọn link rồi đánh dấu **Qua TCP, tới bên
ngoài Studio**.

### SGS1008

Cả hai đầu đều nằm ngoài Studio, nên Studio không còn gì để làm. Hãy để Studio đóng vai một đầu.

### SGS1009

Device id là số từ 0 đến 32767.

### SGS1010

**Độ trễ** phải từ 0 trở lên, và chỉ dùng cho cáp trong bộ nhớ. Đường truyền thật trễ bao nhiêu là do nó.

## Các bước của kịch bản

### SGS2001

Bước này nhắc tới một số hoặc một lệnh mà máy không có. Hãy chọn cái khác trong **Chi tiết**, hoặc thêm nó ở
trang **Máy**.

### SGS2002

*Cảnh báo.* Cấu trúc bản tin khác với tiêu chuẩn. Nếu bạn muốn xem máy trả lời thế nào thì cứ để vậy. Nếu
không, hãy so với ví dụ ở trang **Bản tin**.

### SGS2003

*Cảnh báo.* Bước này chờ, nhưng chưa nói phải làm gì nếu thứ nó chờ không bao giờ tới. Hãy kéo dây từ cổng
**Hết giờ**, ví dụ tới bước **Không đạt** có ghi lý do.

### SGS2004

Project được tạo bằng bản Studio mới hơn, hoặc có người đã viết bước này bằng tay. Hãy cập nhật Studio, hoặc
xóa bước đó.

### SGS2005

Hãy chọn máy cho bước này trong **Chi tiết**, hoặc nối một bước **Máy** vào cổng tím của nó.

### SGS2006

Có ô bắt buộc mà chưa nhập. **Chi tiết** cho biết ô đó cần gì.

### SGS2007

Nội dung trong ô không hợp lệ. Câu báo lỗi cho biết ô cần gì, ví dụ số giây, hoặc một trong vài lựa chọn.

### SGS2008

Có dây dẫn tới một bước hoặc một cổng không tồn tại. Chuyện này xảy ra khi tệp bị sửa bằng tay. Hãy xóa dây
rồi vẽ lại.

### SGS2009

*Cảnh báo.* Không có dây nào dẫn tới bước này, nên nó không bao giờ chạy. Hãy nối dây, hoặc xóa bước. **Bỏ qua
bước này** cũng làm mất cảnh báo.

### SGS2010

Kịch bản này chạy một kịch bản khác, kịch bản đó lại chạy kịch bản này, cứ thế mãi. Hãy bỏ một bước **Chạy
kịch bản khác**.

### SGS2011

Có ô ghi `$tên`, nhưng kịch bản không có biến nào tên như vậy. Hãy thêm ở mục **Biến của kịch bản**, hoặc sửa
lại tên.

### SGS2012

Một cổng bên trái của bước cần có dữ liệu, nhưng chưa nối gì vào.

### SGS2013

Kịch bản hoặc bản tin mà bước này nhắc tới không có trong project. Hãy chọn cái có sẵn.

### SGS2014

Đoạn chữ này không phải là bản tin SML. Câu báo lỗi cho biết sai từ chỗ nào. Thường là thiếu dấu ngoặc nhọn,
hoặc số trong ngoặc vuông không khớp với số phần tử.

### SGS2015

Bước này thuộc về đầu nằm ngoài Studio, mà Studio không ra lệnh cho máy thật tự làm được. Hãy đánh dấu **Bỏ
qua bước này**, hoặc xóa nó. Máy thật sẽ tự làm việc đó.

## Trong lúc chạy

### SGS3001

Đầu bên kia là thật, đồng hồ của nó không chạy nhanh hơn được. Hãy chạy ở tốc độ 1×.

### SGS3002

Kịch bản đi tới một địa chỉ thật mà chưa ai đồng ý. Hãy đọc [điều đó nghĩa là gì](real-machines.md) rồi bật
**Máy thật**.

### SGS3003

Kịch bản kết thúc ở một bước **Không đạt**. Lý do là câu mà người vẽ đã ghi trong bước đó.

### SGS3004

Bước **Phải thỏa mãn** đã so sánh hai giá trị, và kết quả không như yêu cầu. Trace cho biết giá trị đó tới từ
đâu.

### SGS3005

Một bước đi ra ở cổng chưa nối đi đâu, ví dụ **Bị từ chối**. Hãy nối cổng đó tới việc cần làm trong trường hợp
ấy.

### SGS3006

Cần tới một giá trị khi nó chưa có. Bước cung cấp giá trị chưa chạy, hoặc không cho ra giá trị nào. Hãy xem
lại thứ tự các bước.

### SGS3007

Ô này viết thì đúng, nhưng với giá trị của `$tên` trong lần chạy này thì không hợp lệ.

### SGS3008

Có bản tin cần gửi trong khi link chưa sẵn sàng. Hãy đặt bước **Kết nối** ở trước, và kết nối lại sau khi cáp
bị cắt.

### SGS3009

Có lỗi mà Studio không lường trước. Mở thư mục nhật ký từ nút **?**, rồi gửi tệp mới nhất cùng với project cho
người phụ trách Studio.

### SGS3010

Mỗi lúc chỉ chạy một kịch bản. Hãy dừng kịch bản đang chạy, hoặc chờ nó xong.

### SGS3011

Kịch bản cứ chạy vòng quanh mà không chờ gì cả. Hãy đặt một bước **Chờ một lúc**, hoặc một bước có chờ, vào
vòng đó.

### SGS3012

Bản tin này không cần trả lời, hoặc đã được trả lời, hoặc không phải là bản tin vừa nhận. Bước **Trả lời**
phải đứng ngay sau **Khi nhận bản tin**.

### SGS3013

*Cảnh báo.* Máy có việc xảy ra nhưng HOST không nhận được. Câu báo cho biết lý do. Thường là event chưa được
bật: hãy dùng **Bật/tắt event** hoặc **Bật/tắt alarm** trước đó.

### SGS3014

*Cảnh báo.* Có câu trả lời nhưng cấu trúc không đúng. Với máy thật, hãy xem nó trong trace rồi so với tài liệu
của máy.

### SGS3015

*Cảnh báo.* Không có ai trả lời ở địa chỉ này, hoặc bên đó không dùng HSMS. Hãy xem lại địa chỉ, port, tường
lửa, và chương trình bên kia có đang chạy không. Xem [Máy thật](real-machines.md).

### SGS3016

Phát event, bật alarm hay gửi lệnh bằng tay chỉ làm được trong lúc kịch bản đang chạy. Hãy bấm **Chạy** trước. Nếu
kịch bản kết thúc đúng lúc đó, bạn cũng gặp thông báo này.

### SGS3017

Dây chuyền không có kịch bản riêng: nó lấy các lô từ danh sách sản phẩm. Hãy thêm một sản phẩm ở trang
**Sản xuất**, rồi thêm công đoạn cho nó.

### SGS3018

*Cảnh báo.* Trước lô đầu tiên, mỗi máy chạy một kịch bản chuẩn bị, và lần này kịch bản đó không đạt. Lý do nằm ngay
phía trên trong trace. Nếu công đoạn còn máy khác, các lô đi sang máy đó.

### SGS3019

Kế hoạch có số lô nhất định, nhưng vài lô không đi tới cuối. Panel **Lô hàng** cho biết từng lô đang nằm ở đâu và vì
sao. Hãy sửa nguyên nhân rồi bấm **Cho đi tiếp** ở đó trong lúc dây chuyền còn chạy, hoặc chạy lại từ đầu.

## Khai báo của máy

### SGS4001

Hai dòng khai báo của máy trùng số hoặc trùng tên. Mỗi dòng cần một số riêng.

### SGS4002

Một report hoặc event nhắc tới biến hoặc event mà máy không có. Hãy thêm nó, hoặc bỏ số đó đi.

### SGS4003

Giá trị không hợp với kiểu: chữ trong ô kiểu số, hoặc 300 trong kiểu U1. Hãy sửa giá trị hoặc đổi kiểu.

### SGS4004

Trong S5F3, alarm 0 nghĩa là tất cả alarm. Hãy đặt số khác cho alarm này.

## Khách hàng

### SGS5001

*Cảnh báo.* Khách hàng có một điểm khác, nhưng thứ gốc thì đã bị xóa. Nút **Dùng bản chung** ở trang **Khách
hàng** bỏ điểm khác đó đi.

## Sản phẩm và kế hoạch

### SGS6001

Mỗi công đoạn cần ít nhất một máy làm được việc đó. Hãy chọn máy ở trang **Sản xuất**.

### SGS6002

*Cảnh báo.* Có sản phẩm nhưng chưa có công đoạn nào. Dây chuyền bỏ qua nó và làm các sản phẩm khác.

### SGS6003

Mã là thứ được in trên lô hoặc trên từng sản phẩm. Thiếu `{number:0000}` thì mã nào cũng giống nhau. Mỗi số 0 là một
chữ số, nên mẫu này bắt đầu từ 0001.

### SGS6004

Số này quá nhỏ hoặc quá lớn. Câu báo cho biết được đặt từ đâu tới đâu.

### SGS6005

Chữ trong ngoặc nhọn như `{lot.id}`, và các bước về từng sản phẩm, lấy thông tin từ lô đang nằm trên máy. Kịch bản
này không có lô nào, vì chưa lộ trình nào dẫn tới nó. Hãy đưa kịch bản vào một công đoạn ở trang **Sản xuất**, hoặc
viết hẳn một giá trị.

Kịch bản chuẩn bị máy cũng chưa có lô. Nó chỉ biết `{step.name}`, `{step.number}`, `{step.recipe}` và thông tin
của máy.

### SGS6006

Chữ trong ngoặc nhọn trông như thông tin của lô, nhưng không có tên này. Các tên dùng được là `{lot.id}`,
`{lot.product}`, `{lot.size}`, `{lot.hot}`, `{step.name}`, `{step.number}`, `{step.recipe}`,
`{step.seconds}`, `{step.good}`, `{step.bad}`, `{step.material}`, `{unit.code}`, `{unit.number}`,
`{unit.good}`, `{machine.name}` và `{machine.id}`.

### SGS6007

*Cảnh báo.* Nhiều máy cùng chạy kịch bản này, nhưng một bước trong đó chỉ đích danh một máy. Khi lô ở máy khác, bước này
vẫn nói chuyện với máy đó. Hãy chọn bước rồi chọn **Máy trên lộ trình** ở **Chi tiết**. Một máy không nằm trên lộ trình,
ví dụ máy đo dùng chung, thì cứ để đích danh.
