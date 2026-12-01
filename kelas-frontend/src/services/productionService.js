import api from './api'

export default {
    canRevert(id) {
        return api.get(`/production-batches/${id}/reversal`)
    },
    revert(id) {
        return api.post(`/production-batches/${id}/reversal`)
    },
    getAll(filters = {}) {
        return api.get('/production-batches', { params: filters })
    },
    getById(id) {
        return api.get(`/production-batches/${id}`)
    },
    create(data) {
        return api.post('/production-batches', data)
    }
}
