import api from './api'

export default {
    canRevert(id) {
        return api.get(`/sales/${id}/reversal`)
    },
    revert(id) {
        return api.post(`/sales/${id}/reversal`)
    },
    getAll(filters = {}) {
        return api.get('/sales', { params: filters })
    },
    getById(id) {
        return api.get(`/sales/${id}`)
    },
    create(data) {
        return api.post('/sales', data)
    }
}
