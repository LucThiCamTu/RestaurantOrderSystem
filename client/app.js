const API_URL = 'http://localhost:5262';
let currentPage = 1;
const pageSize = 3;

function switchTab(tabId, btnElement) {
    document.querySelectorAll('.tab-panel').forEach(panel => panel.classList.remove('active'));
    document.querySelectorAll('.nav-item').forEach(btn => btn.classList.remove('active'));

    document.getElementById(`tab-${tabId}`).classList.add('active');
    btnElement.classList.add('active');

    if (tabId === 'orders') {
        loadOrders();
    }
}

async function checkSystem() {
    const icon = document.getElementById('status-icon');
    const title = document.getElementById('status-title');
    const message = document.getElementById('status-message');
    const overviewApiStatus = document.getElementById('stat-api-status');

    icon.innerText = '⏳';
    title.innerText = 'Đang kiểm tra...';
    title.style.color = '#1e293b';

    try {
        const res = await fetch(`${API_URL}/api/health`);
        const data = await res.json();
        if (data.success) {
            icon.innerText = '✅';
            title.innerText = 'Hệ thống hoạt động bình thường';
            title.style.color = '#059669';
            message.innerText = data.message;
            if (overviewApiStatus) {
                overviewApiStatus.innerText = 'Hoạt động';
                overviewApiStatus.style.color = '#059669';
            }
        }
    } catch (error) {
        icon.innerText = '❌';
        title.innerText = 'Mất kết nối hệ thống';
        title.style.color = '#dc2626';
        message.innerText = 'Không thể kết nối đến Backend Server. Hãy kiểm tra lại server!';
        if (overviewApiStatus) {
            overviewApiStatus.innerText = 'Mất kết nối';
            overviewApiStatus.style.color = '#dc2626';
        }
    }
}

async function loadMenu(page = 1) {
    currentPage = page;
    const menuContainer = document.getElementById('menu-list');
    const paginationContainer = document.getElementById('pagination');
    const totalMenuStat = document.getElementById('stat-total-menu');

    try {
        const res = await fetch(`${API_URL}/menu?page=${page}&pageSize=${pageSize}`);
        const data = await res.json();
        const items = Array.isArray(data) ? data : (data.items || []);
        const totalItems = Array.isArray(data) ? data.length : (data.totalItems ?? items.length);

        if (totalMenuStat) {
            totalMenuStat.innerText = totalItems;
        }

        if (items.length === 0) {
            menuContainer.innerHTML = '<p style="text-align:center;grid-column:1/-1;">Hiện chưa có món ăn nào trong thực đơn.</p>';
            paginationContainer.innerHTML = '';
            return;
        }

        menuContainer.innerHTML = items.map(item => `
            <div class="menu-card">
                <div>
                    <span class="menu-category">${item.category}</span>
                    <h3>${item.name}</h3>
                    <p class="menu-desc">${item.description}</p>
                </div>
                <div class="menu-footer">
                    <span class="menu-price">${Number(item.price).toLocaleString('vi-VN')} đ</span>
                    <button class="btn-order" onclick="openOrderModal(${item.id}, '${item.name.replace(/'/g, "\\'")}', ${item.price})">+ Đặt món</button>
                </div>
            </div>
        `).join('');

        renderPagination(data.currentPage || 1, data.totalPages || 1);
    } catch (error) {
        menuContainer.innerHTML = '<p style="color:#dc2626;text-align:center;grid-column:1/-1;">Lỗi tải thực đơn từ server!</p>';
        paginationContainer.innerHTML = '';
    }
}

function renderPagination(current, total) {
    const container = document.getElementById('pagination');
    if (total <= 1) {
        container.innerHTML = '';
        return;
    }

    let html = `<button class="page-btn" onclick="loadMenu(${current - 1})" ${current === 1 ? 'disabled' : ''}>« Trước</button>`;
    for (let i = 1; i <= total; i++) {
        html += `<button class="page-btn ${i === current ? 'active' : ''}" onclick="loadMenu(${i})">${i}</button>`;
    }
    html += `<button class="page-btn" onclick="loadMenu(${current + 1})" ${current === total ? 'disabled' : ''}>Sau »</button>`;
    container.innerHTML = html;
}

function openOrderModal(id, name, price) {
    document.getElementById('modal-item-id').value = id;
    document.getElementById('modal-item-name').innerText = `${name} — ${Number(price).toLocaleString('vi-VN')} đ`;
    document.getElementById('order-quantity').value = 1;
    document.getElementById('order-feedback').innerText = '';
    document.getElementById('order-modal').classList.add('show');
}

function closeOrderModal() {
    document.getElementById('order-modal').classList.remove('show');
}

async function submitOrder() {
    const menuItemId = parseInt(document.getElementById('modal-item-id').value);
    const customerName = document.getElementById('customer-name').value.trim();
    const quantity = parseInt(document.getElementById('order-quantity').value);
    const feedback = document.getElementById('order-feedback');
    const btn = document.getElementById('btn-submit-order');

    if (!customerName) {
        feedback.style.color = '#dc2626';
        feedback.innerText = 'Vui lòng nhập tên khách hàng hoặc số bàn!';
        return;
    }

    btn.disabled = true;
    btn.innerText = 'Đang gửi đơn...';

    try {
        const res = await fetch(`${API_URL}/api/orders`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ customerName, menuItemId, quantity })
        });
        const data = await res.json();

        if (res.ok && data.success) {
            feedback.style.color = '#059669';
            feedback.innerText = '✅ ' + data.message;
            loadOrders();
            setTimeout(() => {
                closeOrderModal();
            }, 1200);
        } else {
            feedback.style.color = '#dc2626';
            feedback.innerText = data.message || 'Đặt món thất bại!';
        }
    } catch (error) {
        feedback.style.color = '#dc2626';
        feedback.innerText = 'Lỗi kết nối đến server!';
    } finally {
        btn.disabled = false;
        btn.innerText = 'Xác nhận đặt món';
    }
}

async function loadOrders() {
    const tbody = document.getElementById('orders-table-body');
    const totalOrdersStat = document.getElementById('stat-total-orders');

    try {
        const res = await fetch(`${API_URL}/api/orders`);
        const result = await res.json();
        const orders = result.data || [];

        if (totalOrdersStat) {
            totalOrdersStat.innerText = orders.length;
        }

        if (orders.length === 0) {
            tbody.innerHTML = '<tr><td colspan="8" style="text-align:center;">Chưa có đơn hàng nào. Hãy qua mục Thực đơn để đặt món!</td></tr>';
            return;
        }

        tbody.innerHTML = orders.map(o => {
            const statusClass = o.status === 'Completed' ? 'badge-completed' : (o.status === 'Cooking' ? 'badge-cooking' : 'badge-pending');
            const statusText = o.status === 'Completed' ? 'Hoàn thành' : (o.status === 'Cooking' ? 'Đang nấu' : 'Chờ bếp xử lý');
            const timeStr = new Date(o.createdAt).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit', second: '2-digit' });

            let actionBtn = '';
            if (o.status === 'Pending') {
                actionBtn = `<button class="btn-order" onclick="updateOrderStatus(${o.id}, 'Cooking')">🔥 Nhận nấu</button>`;
            } else if (o.status === 'Cooking') {
                actionBtn = `<button class="btn-primary" style="padding:6px 12px; font-size:12px;" onclick="updateOrderStatus(${o.id}, 'Completed')">✅ Hoàn thành</button>`;
            } else {
                actionBtn = `<span style="color:#15803d; font-weight:600; font-size:13px;">Đã ra món</span>`;
            }

            return `
                <tr>
                    <td><strong>#${o.id}</strong></td>
                    <td>${o.customerName}</td>
                    <td>${o.menuItemName}</td>
                    <td>${o.quantity}</td>
                    <td><strong>${Number(o.totalPrice).toLocaleString('vi-VN')} đ</strong></td>
                    <td><span class="badge ${statusClass}">${statusText}</span></td>
                    <td>${timeStr}</td>
                    <td>${actionBtn}</td>
                </tr>
            `;
        }).join('');
    } catch (error) {
        tbody.innerHTML = '<tr><td colspan="8" style="text-align:center;color:#dc2626;">Lỗi tải danh sách đơn hàng!</td></tr>';
    }
}

async function updateOrderStatus(orderId, newStatus) {
    try {
        const res = await fetch(`${API_URL}/api/orders/${orderId}/status`, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ status: newStatus })
        });
        if (res.ok) {
            loadOrders();
        }
    } catch (error) {
        alert('Lỗi cập nhật trạng thái đơn hàng!');
    }
}

window.addEventListener('DOMContentLoaded', () => {
    checkSystem();
    loadMenu(1);
    loadOrders();
});